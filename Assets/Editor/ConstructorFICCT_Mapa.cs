using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Mapa fiel a los planos de la FICCT (pizarra del usuario):
//  - Planta baja abierta (galería techada con columnas) + 4 pisos cerrados, 3.5 m por nivel.
//  - Huella X -24..24 (oeste→este), Z -9..9 (sur→norte). Pasillo Z -2..2; fila norte Z 2..9; fila sur Z -9..-2.
//  - Una escalera interior (X -15..-6, Z 2..9) y una escalera exterior de emergencia al este (X 24..32.6).
//  - Ascensor X -10..-7, Z -5.5..-2 (decorativo, no se usa en incendio).
//  - Exterior: vereda, asientos frente a la Sala de Docentes, parqueo con autos, camino de ingreso al oeste,
//    muro perimetral, árboles y punto de encuentro.
public static partial class ConstructorFICCT
{
    const int Niveles = 5;               // planta baja + 4 pisos
    const float AnchoPuerta = 1.8f;
    const float AltoPuerta = 2.5f;

    struct Ambiente
    {
        public string nombre;
        public float x0, x1;
        public bool norte;
        public bool abierto;      // sin pared hacia el pasillo (zona de descanso)
        public bool cortafuego;   // su puerta es una PuertaCortafuego (misión)
        public float anchoPuerta;
        public float puertaX;     // centro de la puerta (NaN = centro del ambiente)
        public Ambiente(string nombre, float x0, float x1, bool norte, bool abierto = false, bool cortafuego = false, float anchoPuerta = AnchoPuerta, float puertaX = float.NaN)
        {
            this.nombre = nombre; this.x0 = x0; this.x1 = x1; this.norte = norte;
            this.abierto = abierto; this.cortafuego = cortafuego; this.anchoPuerta = anchoPuerta; this.puertaX = puertaX;
        }
    }

    struct VanoPuerta
    {
        public string nombre;
        public Vector3 bisagra;
        public float ancho;
        public float angulo;
    }

    static readonly List<VanoPuerta> vanosAulas = new List<VanoPuerta>();
    static readonly List<VanoPuerta> vanosCortafuego = new List<VanoPuerta>();
    static readonly List<VanoPuerta> vanosPasillo = new List<VanoPuerta>();   // puertas en paredes a lo largo de Z
    static Font fuenteRotulos;

    static float Y(int nivel) => nivel * AlturaPiso;

    // =====================================================================
    // EDIFICIO
    // =====================================================================

    static void ConstruirEdificioReal(Transform padre, int capa, PaletaMateriales mat)
    {
        vanosAulas.Clear();
        vanosCortafuego.Clear();
        vanosPasillo.Clear();
        fuenteRotulos = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        for (int k = 0; k < Niveles; k++)
        {
            GameObject cont = new GameObject(k == 0 ? "PlantaBaja" : $"Piso_{k}");
            cont.transform.SetParent(padre, false);
            if (k == 0) ConstruirPlantaBaja(cont.transform, capa, mat);
            else ConstruirPisoSuperior(cont.transform, k, capa, mat);
            ConstruirAscensor(cont.transform, k, capa, mat);
        }

        // Escalera interior (fiel al plano) y escalera exterior de emergencia (requisito: 2 salidas).
        GameObject escInt = new GameObject("EscaleraInterior");
        escInt.transform.SetParent(padre, false);
        escInt.transform.position = new Vector3(-15f, 0f, 2f);
        ConstruirEscaleraU(escInt.transform, capa, mat);

        GameObject escExt = new GameObject("EscaleraEmergenciaExterior");
        escExt.transform.SetParent(padre, false);
        escExt.transform.position = new Vector3(25.6f, 0f, 3.5f);
        escExt.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        ConstruirModuloEscalera(escExt.transform, "EscExt", true, capa, mat);

        // Techo del edificio.
        CrearCaja("TechoEdificio", new Vector3(0f, Niveles * AlturaPiso + GrosorLosa * 0.5f, 0f),
            new Vector3(48.4f, GrosorLosa, 18.4f), padre, capa, mat.paredExterior);

        ConstruirExteriorReal(padre, capa, mat);
    }

    static void ConstruirPlantaBaja(Transform t, int capa, PaletaMateriales mat)
    {
        float y = 0f;
        CrearCaja("LosaPlantaBaja", new Vector3(0f, -GrosorLosa * 0.5f, 0f), new Vector3(48f, GrosorLosa, 18f), t, capa, mat.piso);

        // Solo la fila norte tiene recintos; el resto es galería abierta bajo el piso 1.
        Ambiente[] ambientes =
        {
            new Ambiente("Sala de Docentes", -24f, -15f, true),
            new Ambiente("Caja", -6f, -4.25f, true, anchoPuerta: 1.1f),
            new Ambiente("CI Sistemas", -4.25f, -2.5f, true, anchoPuerta: 1.1f),
            new Ambiente("Bibliotecaria", -2.5f, 1f, true, anchoPuerta: 1.2f),
            new Ambiente("Biblioteca", 1f, 16f, true, anchoPuerta: 2.4f),
            new Ambiente("CI Industrial", 16f, 18f, true, anchoPuerta: 1.1f),
            new Ambiente("CI Informatica", 18f, 20f, true, anchoPuerta: 1.1f),
            new Ambiente("CI Redes", 20f, 22f, true, anchoPuerta: 1.1f),
            new Ambiente("Ventas", 22f, 24f, true, anchoPuerta: 1.1f)
        };
        foreach (Ambiente a in ambientes) ConstruirAmbiente(t, a, 0, y, capa, mat);

        // Muros exteriores de la fila norte (la galería queda abierta).
        CrearCaja("MuroNorte", new Vector3(0f, y + AlturaPared * 0.5f, 9f), new Vector3(48f, AlturaPared, GrosorPared), t, capa, mat.paredExterior);
        ParedX("MuroOeste", -24f, 2f, 9f, y, 0f, 0f, t, capa, mat.paredExterior);
        ParedX("MuroEste", 24f, 2f, 9f, y, 0f, 0f, t, capa, mat.paredExterior);

        // Columnas de la galería (sostienen el piso 1).
        for (float x = -24f; x <= 24.01f; x += 6f)
        {
            CrearCaja($"Columna_{x:0}", new Vector3(Mathf.Clamp(x, -23.8f, 23.8f), y + AlturaPared * 0.5f, -8.8f), new Vector3(0.4f, AlturaPared, 0.4f), t, capa, mat.paredExterior);
        }

        // Mobiliario.
        CrearCaja("MesaDocentes", new Vector3(-19.5f, 0.4f, 6f), new Vector3(3f, 0.8f, 1.2f), t, capa, mat.mueble);
        CrearCaja("EstanteBiblio_1", new Vector3(4f, 0.9f, 8.4f), new Vector3(5f, 1.8f, 0.5f), t, capa, mat.mueble);
        CrearCaja("EstanteBiblio_2", new Vector3(11f, 0.9f, 8.4f), new Vector3(5f, 1.8f, 0.5f), t, capa, mat.mueble);
        CrearCaja("MesaBiblio_1", new Vector3(4f, 0.4f, 5.2f), new Vector3(2.4f, 0.8f, 1.1f), t, capa, mat.mueble);
        CrearCaja("MesaBiblio_2", new Vector3(13f, 0.4f, 5.2f), new Vector3(2.4f, 0.8f, 1.1f), t, capa, mat.mueble);
    }

    static void ConstruirPisoSuperior(Transform t, int k, int capa, PaletaMateriales mat)
    {
        float y = Y(k);

        // --- Losas: pasillo entero + baldosas en las filas (las del fondo pueden hundirse: LosaFragil_*).
        if (k == 3)
        {
            // Hueco en el pasillo oeste: llega la escalera que sube desde el piso 2 (X -22.4..-16.4, Z -1.9..-0.3).
            CrearCaja("LosaPasillo_Oeste", new Vector3(-23.2f, y - GrosorLosa * 0.5f, 0f), new Vector3(1.6f, GrosorLosa, 4f), t, capa, mat.piso);
            CrearCaja("LosaPasillo_JuntoHueco", new Vector3(-19.4f, y - GrosorLosa * 0.5f, 0.85f), new Vector3(6f, GrosorLosa, 2.3f), t, capa, mat.piso);
            CrearCaja("LosaPasillo_Este", new Vector3(3.8f, y - GrosorLosa * 0.5f, 0f), new Vector3(40.4f, GrosorLosa, 4f), t, capa, mat.piso);
            Baranda(t, "HuecoEscaleraPasillo_Largo", new Vector3(-19.4f, y, -0.3f), new Vector3(6f, 1.1f, 0.12f), capa, mat);
            Baranda(t, "HuecoEscaleraPasillo_Fin", new Vector3(-22.4f, y, -1.1f), new Vector3(0.12f, 1.1f, 1.6f), capa, mat);
            Rotulo(t, "ESCALERA AL PISO 2", new Vector3(-16.2f, y + 2.7f, -1.1f), Quaternion.Euler(0f, 90f, 0f), 0.03f);
        }
        else
        {
            CrearCaja("LosaPasillo", new Vector3(0f, y - GrosorLosa * 0.5f, 0f), new Vector3(48f, GrosorLosa, 4f), t, capa, mat.piso);
        }
        if (k == 2) ConstruirEscaleraPasilloP2(t, y, capa, mat);
        if (k == 2 || k == 3)
        {
            // Puerta que separa el ala oeste (direcciones / decanatura) del resto del pasillo.
            ParedX($"ParedAlaOeste_N{k}", -15.1f, -2f, 2f, y, 0f, 2.0f, t, capa, mat.pared);
            vanosPasillo.Add(new VanoPuerta { nombre = $"PuertaAlaOeste_N{k}", bisagra = new Vector3(-15.1f, y, -1f), ancho = 2.0f, angulo = 90f });
            Rotulo(t, k == 2 ? "DIRECCIONES DE CARRERA" : "DECANATURA", new Vector3(-14.97f, y + 2.85f, 0f), Quaternion.Euler(0f, -90f, 0f), 0.035f);
        }
        CrearBaldosas(t, k, y, -24f, -15f, true, capa, mat);
        CrearBaldosas(t, k, y, -6f, 24f, true, capa, mat);
        CrearBaldosas(t, k, y, -24f, 24f, false, capa, mat);

        // --- Ambientes.
        List<Ambiente> lista = new List<Ambiente>
        {
            new Ambiente($"Aula {k}01", -6f, 0f, true),
            new Ambiente($"Aula {k}02", 0f, 6.6f, true),
            new Ambiente($"Aula {k}03", 6.6f, 11.2f, true),
            k == 3 ? new Ambiente("LAB REDES", 11.2f, 19.1f, true, cortafuego: true, anchoPuerta: 2.0f)
                   : new Ambiente("Zona de descanso", 11.2f, 19.1f, true, abierto: true),
            new Ambiente("Baño", 19.1f, 24f, true),
            new Ambiente("Oficina", k == 4 ? -15f : -13.8f, -10f, false, anchoPuerta: 1.2f),
            new Ambiente("Oficina", -7f, -4.1f, false, anchoPuerta: 1.2f),
            new Ambiente($"Aula {k}04", -4.1f, 2.4f, false),
            new Ambiente($"Aula {k}05", 2.4f, 9.3f, false),
            new Ambiente($"Aula {k}06", 9.3f, 16.4f, false),
            new Ambiente("Baño", 16.4f, 24f, false)
        };
        switch (k)
        {
            case 1:
                lista.Add(new Ambiente("Oficina", -19.3f, -15f, true, anchoPuerta: 1.2f));
                lista.Add(new Ambiente("CPD", -19.3f, -13.8f, false, cortafuego: true, anchoPuerta: 2.0f));
                break;
            case 2:
                lista.Add(new Ambiente("Dir. Carrera Informatica", -24f, -19.5f, true, anchoPuerta: 1.2f));
                lista.Add(new Ambiente("Direccion de Carrera", -19.5f, -15f, true, anchoPuerta: 1.2f));
                lista.Add(new Ambiente("Dir. Carrera Redes", -24f, -19f, false, anchoPuerta: 1.2f, puertaX: -23.2f));
                lista.Add(new Ambiente("Sala de Reuniones", -19f, -13.8f, false, anchoPuerta: 1.1f, puertaX: -14.45f));
                break;
            case 3:
                lista.Add(new Ambiente("Decanatura", -24f, -19.5f, true, anchoPuerta: 1.2f));
                lista.Add(new Ambiente("Decano", -19.5f, -15f, true, anchoPuerta: 1.2f));
                lista.Add(new Ambiente("Vice Decanatura", -24f, -17f, false, anchoPuerta: 1.2f, puertaX: -23.2f));
                lista.Add(new Ambiente("Vice Decano", -17f, -13.8f, false, anchoPuerta: 1.1f, puertaX: -14.45f));
                break;
        }
        foreach (Ambiente a in lista) ConstruirAmbiente(t, a, k, y, capa, mat);

        // --- Muros exteriores.
        if (k == 1)
        {
            // Balcón abierto al oeste (X -24..-19.3), con baranda.
            CrearCaja("MuroNorte", new Vector3(2.35f, y + AlturaPared * 0.5f, 9f), new Vector3(43.3f, AlturaPared, GrosorPared), t, capa, mat.paredExterior);
            CrearCaja("MuroSur", new Vector3(2.35f, y + AlturaPared * 0.5f, -9f), new Vector3(43.3f, AlturaPared, GrosorPared), t, capa, mat.paredExterior);
            Baranda(t, "BalconOeste", new Vector3(-24f, y, 0f), new Vector3(0.12f, 1.1f, 18f), capa, mat);
            Baranda(t, "BalconNorte", new Vector3(-21.65f, y, 9f), new Vector3(4.7f, 1.1f, 0.12f), capa, mat);
            Baranda(t, "BalconSur", new Vector3(-21.65f, y, -9f), new Vector3(4.7f, 1.1f, 0.12f), capa, mat);
            Rotulo(t, "BALCON", new Vector3(-19.45f, y + 2.75f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.05f);
        }
        else
        {
            CrearCaja("MuroNorte", new Vector3(0f, y + AlturaPared * 0.5f, 9f), new Vector3(48f, AlturaPared, GrosorPared), t, capa, mat.paredExterior);
            CrearCaja("MuroSur", new Vector3(0f, y + AlturaPared * 0.5f, -9f), new Vector3(48f, AlturaPared, GrosorPared), t, capa, mat.paredExterior);
            ParedX("MuroOeste", -24f, -9f, 9f, y, 0f, 0f, t, capa, mat.paredExterior);
        }
        // Este: puerta a la escalera exterior de emergencia.
        ParedX("MuroEste_SalidaEmergencia", 24f, -9f, 9f, y, 0f, 2.0f, t, capa, mat.paredExterior);
        Rotulo(t, "SALIDA DE\nEMERGENCIA", new Vector3(23.85f, y + 2.85f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.05f);

        // --- Piso 4: Auditorio en todo el extremo oeste.
        if (k == 4)
        {
            ParedX("MuroAuditorio", -15f, -9f, 9f, y, 0f, 3.0f, t, capa, mat.pared);
            Rotulo(t, "AUDITORIO", new Vector3(-14.85f, y + 2.8f, 0f), Quaternion.Euler(0f, -90f, 0f), 0.06f);
            CrearCaja("Tarima", new Vector3(-23f, y + 0.2f, 0f), new Vector3(2f, 0.4f, 12f), t, capa, mat.mueble);
            for (float x = -21f; x <= -16.5f; x += 1.3f)
            {
                CrearCaja($"Butacas_N_{x:0.0}", new Vector3(x, y + 0.25f, 5f), new Vector3(0.5f, 0.5f, 6f), t, capa, mat.mueble);
                CrearCaja($"Butacas_S_{x:0.0}", new Vector3(x, y + 0.25f, -5f), new Vector3(0.5f, 0.5f, 6f), t, capa, mat.mueble);
            }
        }

        // --- Cubículos en los baños.
        foreach (Ambiente a in lista)
        {
            if (a.nombre == "Baño") ConstruirCubiculosBano(t, a, y, capa, mat);
        }

        // --- Mobiliario.
        if (k == 3) CrearMesasLaboratorio(t, new Vector3(15.15f, y, 6.3f), capa, mat);
        if (k == 1)
        {
            for (int i = 0; i < 3; i++)
                CrearCaja($"RackCPD_{i}", new Vector3(-18.2f + i * 1.5f, y + 1f, -7.6f), new Vector3(0.7f, 2f, 1f), t, capa, mat.pcPantalla);
        }
        if (k != 3)
        {
            CrearBancas(t, $"Descanso_N{k}", 15.15f, y, 6f, capa, mat);
        }
        foreach (Ambiente a in lista)
        {
            if (!a.nombre.StartsWith("Aula")) continue;
            float cx = (a.x0 + a.x1) * 0.5f;
            float zM = a.norte ? 7.6f : -7.6f;
            CrearCaja($"Mesas_{a.nombre}", new Vector3(cx, y + 0.4f, zM), new Vector3((a.x1 - a.x0) - 1.6f, 0.8f, 0.9f), t, capa, mat.mueble);
        }
    }

    // Escalera recta en el pasillo oeste del piso 2 que sube solo al piso 3 (las rayitas rojas del plano).
    static void ConstruirEscaleraPasilloP2(Transform t, float y, int capa, PaletaMateriales mat)
    {
        const float x0 = -22.4f, x1 = -16.4f, zC = -1.1f, ancho = 1.6f;
        float corrida = x1 - x0;
        float angulo = Mathf.Atan2(AlturaPiso, corrida) * Mathf.Rad2Deg;
        float largo = Mathf.Sqrt(corrida * corrida + AlturaPiso * AlturaPiso) + 0.3f;
        Quaternion rot = Quaternion.Euler(0f, 0f, angulo);
        Vector3 normal = rot * Vector3.up;
        Vector3 centroSup = new Vector3((x0 + x1) * 0.5f, y + AlturaPiso * 0.5f, zC);

        GameObject rampa = CrearCaja("EscaleraPasillo_P2aP3", centroSup - normal * (GrosorLosa * 0.5f), new Vector3(largo, GrosorLosa, ancho), t, capa, mat.rampa);
        rampa.transform.rotation = rot;
        GameObject bar = CrearCaja("Baranda_EscaleraPasillo", new Vector3(centroSup.x, centroSup.y, zC + ancho * 0.5f) + normal * 0.55f, new Vector3(5.4f, 1.1f, 0.12f), t, capa, mat.baranda);
        bar.transform.rotation = rot;
        Rotulo(t, "ESCALERA AL PISO 3", new Vector3(x0 - 0.1f, y + 2.7f, zC), Quaternion.Euler(0f, -90f, 0f), 0.03f);
    }

    // Cubículos de inodoro contra la pared del fondo y un lavamanos junto a la pared oeste del baño.
    static void ConstruirCubiculosBano(Transform t, Ambiente a, float y, int capa, PaletaMateriales mat)
    {
        const float anchoCub = 1.3f, fondoCub = 1.6f, alto = 2.0f, hueco = 0.65f;
        float zFondo = a.norte ? 9f : -9f;
        float signo = a.norte ? -1f : 1f;               // hacia el pasillo
        float zFrente = zFondo + signo * fondoCub;
        float zMedio = zFondo + signo * fondoCub * 0.5f;
        int n = Mathf.FloorToInt((a.x1 - a.x0 - 0.5f) / anchoCub);
        float inicio = a.x1 - 0.1f - n * anchoCub;
        float panel = (anchoCub - hueco) * 0.5f;

        for (int i = 0; i <= n; i++)
        {
            float x = inicio + i * anchoCub;
            CrearCaja($"Cubiculo_Div_{a.x0:0}_{i}", new Vector3(x, y + alto * 0.5f, zMedio), new Vector3(0.06f, alto, fondoCub), t, capa, mat.paredExterior);
        }
        for (int i = 0; i < n; i++)
        {
            float sx = inicio + i * anchoCub;
            CrearCaja($"Cubiculo_FrenteA_{a.x0:0}_{i}", new Vector3(sx + panel * 0.5f, y + alto * 0.5f, zFrente), new Vector3(panel, alto, 0.06f), t, capa, mat.paredExterior);
            CrearCaja($"Cubiculo_FrenteB_{a.x0:0}_{i}", new Vector3(sx + anchoCub - panel * 0.5f, y + alto * 0.5f, zFrente), new Vector3(panel, alto, 0.06f), t, capa, mat.paredExterior);
            CrearCaja($"Inodoro_{a.x0:0}_{i}", new Vector3(sx + anchoCub * 0.5f, y + 0.22f, zFondo + signo * 0.45f), new Vector3(0.42f, 0.44f, 0.6f), t, capa, mat.lamparaEncendida);
            CrearCaja($"Tanque_{a.x0:0}_{i}", new Vector3(sx + anchoCub * 0.5f, y + 0.6f, zFondo + signo * 0.18f), new Vector3(0.45f, 0.4f, 0.18f), t, capa, mat.lamparaEncendida);
        }
        float zLav = a.norte ? 4.2f : -4.2f;
        CrearCaja($"Lavamanos_{a.x0:0}", new Vector3(a.x0 + 0.38f, y + 0.42f, zLav), new Vector3(0.55f, 0.85f, 2.0f), t, capa, mat.lamparaEncendida);
        GameObject espejo = CrearCaja($"Espejo_{a.x0:0}", new Vector3(a.x0 + 0.13f, y + 1.55f, zLav), new Vector3(0.03f, 0.8f, 1.8f), t, 0, mat.pcPantalla);
        Object.DestroyImmediate(espejo.GetComponent<Collider>());
    }

    // Tres bancas paralelas orientadas norte-sur, con respaldo (como en el plano).
    static void CrearBancas(Transform t, string prefijo, float xCentro, float y, float zCentro, int capa, PaletaMateriales mat)
    {
        for (int i = 0; i < 3; i++)
        {
            float x = xCentro + (i - 1) * 2.4f;
            CrearCaja($"Banca_{prefijo}_{i + 1}", new Vector3(x, y + 0.23f, zCentro), new Vector3(0.6f, 0.45f, 2.2f), t, capa, mat.mueble);
            CrearCaja($"Respaldo_{prefijo}_{i + 1}", new Vector3(x - 0.27f, y + 0.65f, zCentro), new Vector3(0.08f, 0.5f, 2.2f), t, capa, mat.mueble);
        }
    }

    // =====================================================================
    // ESCALERA INTERIOR EN "U" (como la real): subís un tramo, descanso, doblás a la derecha y subís otro tramo.
    //  Local: u (X) 0..9, v (Z) 0..7. Descanso de piso u 0..1.5 (entrada desde el pasillo, v=0 da al pasillo).
    //  Tramo 1: carril A (v 3.5..7), u 1.5→7.5, sube media altura. Descanso intermedio u 7.5..9.
    //  Tramo 2: carril B (v 0..3.5), u 7.5→1.5, sube la otra media altura y llega al piso siguiente.
    // =====================================================================
    static void ConstruirEscaleraU(Transform marco, int capa, PaletaMateriales mat)
    {
        const float corrida = 6f;
        float media = AlturaPiso * 0.5f;
        float angulo = Mathf.Atan2(media, corrida) * Mathf.Rad2Deg;
        float largo = Mathf.Sqrt(corrida * corrida + media * media) + 0.3f;

        for (int k = 0; k < Niveles; k++)
        {
            float y = Y(k);
            if (k > 0)
            {
                CajaLocal(marco, $"EscInt_DescansoPiso_N{k}", new Vector3(0.75f, y - 0.1f, 3.5f), new Vector3(1.5f, GrosorLosa, 7f), Quaternion.identity, capa, mat.piso);
            }
            // Baranda hacia el pasillo (no tapa la entrada del descanso u 0..1.5).
            CajaLocal(marco, $"EscInt_BarPasillo_N{k}", new Vector3(5.25f, y + 0.55f, 0f), new Vector3(7.5f, 1.1f, 0.12f), Quaternion.identity, capa, mat.baranda);
            if (k == Niveles - 1)
            {
                // Último piso: baranda entre el descanso y el hueco del tramo 1 que viene de abajo.
                CajaLocal(marco, $"EscInt_BarHueco_N{k}", new Vector3(1.5f, y + 0.55f, 5.25f), new Vector3(0.12f, 1.1f, 3.5f), Quaternion.identity, capa, mat.baranda);
                continue;
            }

            // Descanso intermedio.
            CajaLocal(marco, $"EscInt_DescansoMedio_N{k}", new Vector3(8.25f, y + media - 0.1f, 3.5f), new Vector3(1.5f, GrosorLosa, 7f), Quaternion.identity, capa, mat.piso);

            for (int tramo = 0; tramo < 2; tramo++)
            {
                bool t1 = tramo == 0;
                float vc = t1 ? 5.25f : 1.75f;
                float yBase = y + (t1 ? 0f : media);
                Quaternion rot = Quaternion.Euler(0f, 0f, t1 ? angulo : -angulo);
                Vector3 normal = rot * Vector3.up;
                Vector3 centroSup = new Vector3(4.5f, yBase + media * 0.5f, vc);

                // Rampa invisible (la pisan el jugador y el NavMesh) + escalones visibles.
                GameObject rampa = CajaLocal(marco, $"EscInt_Rampa_N{k}_T{tramo + 1}", centroSup - normal * (GrosorLosa * 0.5f), new Vector3(largo, GrosorLosa, 3.3f), rot, capa, mat.rampa);
                rampa.GetComponent<Renderer>().enabled = false;
                const int escalones = 10;
                float huella = corrida / escalones;
                float contra = media / escalones;
                for (int e = 0; e < escalones; e++)
                {
                    float u = t1 ? 1.5f + huella * (e + 0.5f) : 7.5f - huella * (e + 0.5f);
                    float tope = yBase + contra * (e + 1f) - contra * 0.5f;
                    GameObject esc = CajaLocal(marco, $"EscInt_Escalon_N{k}_T{tramo + 1}_{e}", new Vector3(u, tope - 0.15f, vc), new Vector3(huella + 0.02f, 0.3f, 3.3f), Quaternion.identity, 0, mat.rampa);
                    Object.DestroyImmediate(esc.GetComponent<Collider>());
                }

                // Barandas inclinadas: entre carriles y, en el tramo 2, del lado del pasillo.
                CajaLocal(marco, $"EscInt_BarCentro_N{k}_T{tramo + 1}", new Vector3(4.5f, centroSup.y, 3.5f) + normal * 0.55f, new Vector3(5.4f, 1.1f, 0.12f), rot, capa, mat.baranda);
                if (!t1)
                    CajaLocal(marco, $"EscInt_BarLado_N{k}", new Vector3(4.5f, centroSup.y, 0.06f) + normal * 0.55f, new Vector3(5.4f, 1.1f, 0.12f), rot, capa, mat.baranda);
            }
        }
    }

    static void CrearBaldosas(Transform t, int k, float y, float xMin, float xMax, bool norte, int capa, PaletaMateriales mat)
    {
        int n = Mathf.RoundToInt((xMax - xMin) / 3f);
        float ancho = (xMax - xMin) / n;
        float[] zCentros = norte ? new[] { 3.75f, 7.25f } : new[] { -3.75f, -7.25f };
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                // Solo las del fondo de cada fila (lejos del pasillo) se pueden hundir.
                float cx = xMin + ancho * (i + 0.5f);
                string prefijo = j == 1 && cx < 15.5f ? "LosaFragil" : "LosaPiso";   // los baños no se hunden
                CrearCaja($"{prefijo}_{k}_{(norte ? "N" : "S")}{i}_{j}", new Vector3(cx, y - GrosorLosa * 0.5f, zCentros[j]),
                    new Vector3(ancho - 0.02f, GrosorLosa, 3.48f), t, capa, mat.piso);
            }
        }
    }

    // Un ambiente con su pared al pasillo (con puerta), sus paredes laterales y su cartel.
    static void ConstruirAmbiente(Transform t, Ambiente a, int k, float y, int capa, PaletaMateriales mat)
    {
        float zPasillo = a.norte ? 2f : -2f;
        float zFondo = a.norte ? 9f : -9f;
        float cx = float.IsNaN(a.puertaX) ? (a.x0 + a.x1) * 0.5f : a.puertaX;

        ParedX($"Lado_{a.nombre}_{a.x0:0.0}", a.x0, Mathf.Min(zPasillo, zFondo), Mathf.Max(zPasillo, zFondo), y, 0f, 0f, t, capa, mat.pared);
        ParedX($"Lado_{a.nombre}_{a.x1:0.0}", a.x1, Mathf.Min(zPasillo, zFondo), Mathf.Max(zPasillo, zFondo), y, 0f, 0f, t, capa, mat.pared);

        if (!a.abierto)
        {
            CrearParedConVanoZ($"Frente_{a.nombre}_{a.x0:0.0}", a.x0, a.x1, zPasillo, y, cx, a.anchoPuerta, AltoPuerta, t, capa, mat.pared);
            VanoPuerta vano = new VanoPuerta
            {
                nombre = $"Puerta_N{k}_{a.nombre}_{a.x0:0.0}",
                bisagra = new Vector3(cx - a.anchoPuerta * 0.5f, y, zPasillo),
                ancho = a.anchoPuerta,
                angulo = a.norte ? -90f : 90f
            };
            if (a.cortafuego) vanosCortafuego.Add(vano); else vanosAulas.Add(vano);
        }

        // Cartel del ambiente sobre la puerta, legible desde el pasillo.
        float zRot = a.norte ? zPasillo - 0.13f : zPasillo + 0.13f;
        Quaternion rot = a.norte ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
        Rotulo(t, a.nombre.ToUpperInvariant(), new Vector3(cx, y + 2.8f, zRot), rot, a.x1 - a.x0 < 2.5f ? 0.028f : 0.04f);
    }

    static void ConstruirAscensor(Transform t, int k, int capa, PaletaMateriales mat)
    {
        float y = Y(k);
        CrearCaja("Ascensor", new Vector3(-8.5f, y + AlturaPared * 0.5f, -3.75f), new Vector3(3f, AlturaPared, 3.5f), t, capa, mat.paredExterior);
        GameObject puerta = CrearCaja("PuertaAscensor", new Vector3(-8.5f, y + 1.1f, -1.97f), new Vector3(1.4f, 2.2f, 0.06f), t, 0, mat.baranda);
        Object.DestroyImmediate(puerta.GetComponent<Collider>());
        Rotulo(t, "ASCENSOR\nNO USAR EN INCENDIO", new Vector3(-8.5f, y + 2.6f, -1.9f), Quaternion.Euler(0f, 180f, 0f), 0.028f);
    }

    // Pared a lo largo de Z (X constante) con un vano opcional centrado en zVano.
    static void ParedX(string nombre, float x, float zMin, float zMax, float y, float zVano, float anchoVano,
        Transform padre, int capa, Material mat)
    {
        if (anchoVano <= 0f)
        {
            CrearCaja(nombre, new Vector3(x, y + AlturaPared * 0.5f, (zMin + zMax) * 0.5f),
                new Vector3(GrosorPared, AlturaPared, zMax - zMin), padre, capa, mat);
            return;
        }
        float a = zVano - anchoVano * 0.5f;
        float b = zVano + anchoVano * 0.5f;
        if (a > zMin + 0.05f)
            CrearCaja($"{nombre}_A", new Vector3(x, y + AlturaPared * 0.5f, (zMin + a) * 0.5f), new Vector3(GrosorPared, AlturaPared, a - zMin), padre, capa, mat);
        if (zMax > b + 0.05f)
            CrearCaja($"{nombre}_B", new Vector3(x, y + AlturaPared * 0.5f, (b + zMax) * 0.5f), new Vector3(GrosorPared, AlturaPared, zMax - b), padre, capa, mat);
        float dintel = AlturaPared - AltoPuerta;
        CrearCaja($"{nombre}_Dintel", new Vector3(x, y + AltoPuerta + dintel * 0.5f, zVano), new Vector3(GrosorPared, dintel, anchoVano), padre, capa, mat);
    }

    // Baranda de 1.1 m apoyada en "baseCentro" (y = suelo).
    static GameObject Baranda(Transform padre, string nombre, Vector3 baseCentro, Vector3 tamano, int capa, PaletaMateriales mat)
    {
        return CrearCaja($"Baranda_{nombre}", baseCentro + Vector3.up * (tamano.y * 0.5f), tamano, padre, capa, mat.baranda);
    }

    static void Rotulo(Transform padre, string texto, Vector3 pos, Quaternion rot, float tamano)
    {
        RotuloCara(padre, texto, pos, rot, tamano);
        RotuloCara(padre, texto, pos, rot * Quaternion.Euler(0f, 180f, 0f), tamano);
    }

    static void RotuloCara(Transform padre, string texto, Vector3 pos, Quaternion rot, float tamano)
    {
        GameObject obj = new GameObject($"Cartel_{texto.Replace("\n", " ")}");
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        obj.transform.rotation = rot;
        TextMesh tm = obj.AddComponent<TextMesh>();
        tm.text = texto;
        tm.font = fuenteRotulos;
        tm.fontSize = 60;
        tm.characterSize = tamano;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.08f, 0.1f, 0.18f);
        if (fuenteRotulos != null) obj.GetComponent<MeshRenderer>().sharedMaterial = fuenteRotulos.material;
    }

    // =====================================================================
    // ESCALERA (módulo reutilizable, en coordenadas locales)
    //  u (X local) = recorrido 0..9: descanso 0..1.5, rampa 1.5..7.5, descanso 7.5..9.
    //  v (Z local) = 0..7: carril B 0..3.5 (lado del pasillo), carril A 3.5..7.
    //  Desde el nivel k sube una rampa: k par → carril A (u crece); k impar → carril B (u decrece).
    // =====================================================================

    static void ConstruirModuloEscalera(Transform marco, string prefijo, bool exterior, int capa, PaletaMateriales mat)
    {
        const float corrida = 6f;
        float angulo = Mathf.Atan2(AlturaPiso, corrida) * Mathf.Rad2Deg;
        float largo = Mathf.Sqrt(corrida * corrida + AlturaPiso * AlturaPiso) + 0.3f;
        // Las barandas inclinadas son más cortas que la rampa para no invadir los descansos (si no, cortan el paso).
        const float largoBaranda = 5.4f;

        for (int k = 0; k < Niveles; k++)
        {
            float y = Y(k);
            if (k > 0)
            {
                bool huecoEnA = (k - 1) % 2 == 0;   // la rampa que llega desde abajo
                float vSolido = huecoEnA ? 1.75f : 5.25f;

                CajaLocal(marco, $"{prefijo}_DescansoO_N{k}", new Vector3(0.75f, y - 0.1f, 3.5f), new Vector3(1.5f, GrosorLosa, 7f), Quaternion.identity, capa, mat.piso);
                CajaLocal(marco, $"{prefijo}_DescansoE_N{k}", new Vector3(8.25f, y - 0.1f, 3.5f), new Vector3(1.5f, GrosorLosa, 7f), Quaternion.identity, capa, mat.piso);
                CajaLocal(marco, $"{prefijo}_Losa_N{k}", new Vector3(4.5f, y - 0.1f, vSolido), new Vector3(6f, GrosorLosa, 3.5f), Quaternion.identity, capa, mat.piso);

                // Barandas alrededor del hueco.
                CajaLocal(marco, $"{prefijo}_BarHuecoCentro_N{k}", new Vector3(4.5f, y + 0.55f, 3.5f), new Vector3(6f, 1.1f, 0.12f), Quaternion.identity, capa, mat.baranda);
                if (huecoEnA)
                {
                    CajaLocal(marco, $"{prefijo}_BarHuecoFin_N{k}", new Vector3(1.5f, y + 0.55f, 5.25f), new Vector3(0.12f, 1.1f, 3.5f), Quaternion.identity, capa, mat.baranda);
                }
                else
                {
                    CajaLocal(marco, $"{prefijo}_BarHuecoLado_N{k}", new Vector3(4.5f, y + 0.55f, 0f), new Vector3(6f, 1.1f, 0.12f), Quaternion.identity, capa, mat.baranda);
                    CajaLocal(marco, $"{prefijo}_BarHuecoFin_N{k}", new Vector3(7.5f, y + 0.55f, 1.75f), new Vector3(0.12f, 1.1f, 3.5f), Quaternion.identity, capa, mat.baranda);
                }

                if (exterior)
                {
                    // Pasarela pegada al edificio (une la puerta de emergencia con ambos descansos) y barandas al vacío.
                    // Pasarela solo desde la puerta (u 2.5..4.5) hasta el descanso que se usa en este nivel.
                    bool haciaEste = k % 2 == 1;
                    float pu0 = haciaEste ? 2.5f : 0f, pu1 = haciaEste ? 9f : 4.5f;
                    CajaLocal(marco, $"{prefijo}_Pasarela_N{k}", new Vector3((pu0 + pu1) * 0.5f, y - 0.1f, -0.8f), new Vector3(pu1 - pu0, GrosorLosa, 1.6f), Quaternion.identity, capa, mat.piso);
                    CajaLocal(marco, $"{prefijo}_BarPasarelaFin_N{k}", new Vector3(haciaEste ? pu0 : pu1, y + 0.55f, -0.8f), new Vector3(0.12f, 1.1f, 1.6f), Quaternion.identity, capa, mat.baranda);
                    CajaLocal(marco, $"{prefijo}_BarExtLargo_N{k}", new Vector3(4.5f, y + 0.55f, 7f), new Vector3(9f, 1.1f, 0.12f), Quaternion.identity, capa, mat.baranda);
                    CajaLocal(marco, $"{prefijo}_BarExtIni_N{k}", new Vector3(0f, y + 0.55f, 2.7f), new Vector3(0.12f, 1.1f, 8.6f), Quaternion.identity, capa, mat.baranda);
                    CajaLocal(marco, $"{prefijo}_BarExtFin_N{k}", new Vector3(9f, y + 0.55f, 2.7f), new Vector3(0.12f, 1.1f, 8.6f), Quaternion.identity, capa, mat.baranda);
                }
            }

            if (k < Niveles - 1)
            {
                bool carrilA = k % 2 == 0;
                float vc = carrilA ? 5.25f : 1.75f;
                Quaternion rot = Quaternion.Euler(0f, 0f, carrilA ? angulo : -angulo);
                Vector3 normal = rot * Vector3.up;
                Vector3 centroSup = new Vector3(4.5f, y + AlturaPiso * 0.5f, vc);
                CajaLocal(marco, $"{prefijo}_Rampa_N{k}", centroSup - normal * (GrosorLosa * 0.5f), new Vector3(largo, GrosorLosa, 3.3f), rot, capa, mat.rampa);

                // Barandas inclinadas en los lados abiertos de la rampa.
                CajaLocal(marco, $"{prefijo}_BarRampaCentro_N{k}", new Vector3(4.5f, centroSup.y, 3.5f) + normal * 0.55f, new Vector3(largoBaranda, 1.1f, 0.12f), rot, capa, mat.baranda);
                if (!carrilA)
                    CajaLocal(marco, $"{prefijo}_BarRampaPasillo_N{k}", new Vector3(4.5f, centroSup.y, 0f) + normal * 0.55f, new Vector3(largoBaranda, 1.1f, 0.12f), rot, capa, mat.baranda);
                else if (exterior)
                    CajaLocal(marco, $"{prefijo}_BarRampaExt_N{k}", new Vector3(4.5f, centroSup.y, 7f) + normal * 0.55f, new Vector3(largoBaranda, 1.1f, 0.12f), rot, capa, mat.baranda);
            }
        }
    }

    static GameObject CajaLocal(Transform marco, string nombre, Vector3 local, Vector3 tamano, Quaternion rotLocal, int capa, Material mat)
    {
        GameObject obj = CrearCaja(nombre, marco.TransformPoint(local), tamano, marco, capa, mat);
        obj.transform.localPosition = local;
        obj.transform.localRotation = rotLocal;
        return obj;
    }

    // =====================================================================
    // EXTERIOR
    // =====================================================================

    static void ConstruirExteriorReal(Transform padre, int capa, PaletaMateriales mat)
    {
        GameObject cont = new GameObject("Exterior");
        cont.transform.SetParent(padre, false);
        Transform t = cont.transform;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material pasto = GuardarMaterial("Mat_Pasto", lit, new Color(0.34f, 0.5f, 0.27f), 0.1f);
        Material asfalto = GuardarMaterial("Mat_Asfalto", lit, new Color(0.2f, 0.2f, 0.21f), 0.2f);
        AplicarTextura(pasto, "pasto", 0.5f);
        AplicarTextura(asfalto, "asfalto", 0.5f);
        Material linea = GuardarMaterial("Mat_LineaBlanca", lit, new Color(0.92f, 0.92f, 0.9f), 0.2f);
        Material tronco = GuardarMaterial("Mat_Tronco", lit, new Color(0.36f, 0.25f, 0.16f), 0.1f);
        Material copa = GuardarMaterial("Mat_Copa", lit, new Color(0.2f, 0.42f, 0.2f), 0.1f);
        Material[] autos =
        {
            GuardarMaterial("Mat_Auto_Rojo", lit, new Color(0.65f, 0.1f, 0.1f), 0.7f),
            GuardarMaterial("Mat_Auto_Blanco", lit, new Color(0.88f, 0.88f, 0.9f), 0.7f),
            GuardarMaterial("Mat_Auto_Azul", lit, new Color(0.15f, 0.25f, 0.55f), 0.7f),
            GuardarMaterial("Mat_Auto_Gris", lit, new Color(0.45f, 0.46f, 0.48f), 0.7f)
        };

        // Suelo general del predio (pasto) y vereda/galería frente al edificio.
        CrearCaja("SueloPredio", new Vector3(0f, -0.12f, -10f), new Vector3(82f, 0.2f, 62f), t, capa, pasto);
        CrearCaja("Vereda", new Vector3(0f, -0.1f, -10.5f), new Vector3(48f, 0.2f, 3f), t, capa, mat.patio);
        CrearCaja("VeredaEste", new Vector3(28.5f, -0.1f, -1f), new Vector3(9f, 0.2f, 20f), t, capa, mat.patio);

        // Zona de asientos bajo el edificio (galería), frente a la Sala de Docentes: 3 bancas paralelas.
        CrearBancas(t, "Asientos_PB", -19.5f, 0f, -5.5f, capa, mat);
        Rotulo(t, "ASIENTOS", new Vector3(-19.5f, 2.6f, -8.6f), Quaternion.Euler(0f, 180f, 0f), 0.04f);

        // Parqueo: cordón, asfalto, líneas y autos.
        CrearCaja("Cordon_Parqueo", new Vector3(10f, 0.075f, -16f), new Vector3(28f, 0.15f, 0.3f), t, capa, mat.paredExterior);
        CrearCaja("Asfalto_Parqueo", new Vector3(10f, -0.09f, -23f), new Vector3(28f, 0.2f, 14f), t, capa, asfalto);
        for (int i = 0; i <= 9; i++)
        {
            float x = -3f + i * 3f;
            GameObject l1 = CrearCaja($"Linea_A{i}", new Vector3(x, 0.02f, -18.7f), new Vector3(0.12f, 0.02f, 5f), t, 0, linea);
            Object.DestroyImmediate(l1.GetComponent<Collider>());
            GameObject l2 = CrearCaja($"Linea_B{i}", new Vector3(x, 0.02f, -27.3f), new Vector3(0.12f, 0.02f, 5f), t, 0, linea);
            Object.DestroyImmediate(l2.GetComponent<Collider>());
        }
        float[] xAutos = { -1.5f, 4.5f, 7.5f, 13.5f, 19.5f, 22.5f };
        for (int i = 0; i < xAutos.Length; i++)
        {
            CrearAuto(t, $"Auto_A{i}", new Vector3(xAutos[i], 0f, -18.7f), autos[i % autos.Length], capa);
            if (i % 2 == 0) CrearAuto(t, $"Auto_B{i}", new Vector3(xAutos[i] + 3f, 0f, -27.3f), autos[(i + 1) % autos.Length], capa);
        }
        Rotulo(t, "PARQUEO", new Vector3(10f, 1.8f, -15.7f), Quaternion.Euler(0f, 180f, 0f), 0.07f);

        // Camino de ingreso al oeste (dos cordones), portón y muro perimetral hacia el norte.
        CrearCaja("Camino_Ingreso", new Vector3(-32f, -0.09f, -13f), new Vector3(16f, 0.2f, 4f), t, capa, asfalto);
        CrearCaja("Cordon_Ingreso_S", new Vector3(-32f, 0.075f, -15.1f), new Vector3(16f, 0.15f, 0.25f), t, capa, mat.paredExterior);
        CrearCaja("Cordon_Ingreso_N", new Vector3(-32f, 0.075f, -10.9f), new Vector3(16f, 0.15f, 0.25f), t, capa, mat.paredExterior);
        CrearCaja("Porton_PilarS", new Vector3(-28f, 1.25f, -15.4f), new Vector3(0.5f, 2.5f, 0.5f), t, capa, mat.paredExterior);
        CrearCaja("Porton_PilarN", new Vector3(-28f, 1.25f, -10.6f), new Vector3(0.5f, 2.5f, 0.5f), t, capa, mat.paredExterior);
        CrearCaja("MuroPerimetral_Oeste", new Vector3(-28f, 1.2f, 4.9f), new Vector3(0.3f, 2.4f, 30.6f), t, capa, mat.paredExterior);
        CrearCaja("MuroPerimetral_OesteSur", new Vector3(-28f, 1.2f, -27.8f), new Vector3(0.3f, 2.4f, 24.4f), t, capa, mat.paredExterior);
        Rotulo(t, "INGRESO FICCT", new Vector3(-28f, 2.9f, -13f), Quaternion.Euler(0f, 90f, 0f), 0.06f);

        // Árboles.
        Vector2[] arboles = { new Vector2(-34f, -24f), new Vector2(-34f, -32f), new Vector2(-23f, -32f), new Vector2(30f, -24f),
                              new Vector2(31f, -33f), new Vector2(-34f, 6f), new Vector2(32f, 14f), new Vector2(0f, 15f) };
        for (int i = 0; i < arboles.Length; i++)
        {
            Vector3 b = new Vector3(arboles[i].x, 0f, arboles[i].y);
            GameObject tr = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tr.name = $"Arbol_{i}_Tronco";
            tr.transform.SetParent(t, false);
            tr.transform.position = b + Vector3.up * 1.5f;
            tr.transform.localScale = new Vector3(0.4f, 1.5f, 0.4f);
            tr.layer = capa;
            tr.isStatic = true;
            tr.GetComponent<Renderer>().sharedMaterial = tronco;
            GameObject cp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cp.name = $"Arbol_{i}_Copa";
            cp.transform.SetParent(t, false);
            cp.transform.position = b + Vector3.up * 3.6f;
            cp.transform.localScale = Vector3.one * 3f;
            cp.isStatic = true;
            Object.DestroyImmediate(cp.GetComponent<Collider>());
            cp.GetComponent<Renderer>().sharedMaterial = copa;
        }
    }

    static void CrearAuto(Transform t, string nombre, Vector3 pos, Material color, int capa)
    {
        GameObject raiz = new GameObject(nombre);
        raiz.transform.SetParent(t, false);
        raiz.transform.position = pos;
        GameObject cuerpo = CrearCaja("Carroceria", pos + new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 0.8f, 4.2f), raiz.transform, capa, color);
        GameObject cabina = CrearCaja("Cabina", pos + new Vector3(0f, 1.3f, -0.2f), new Vector3(1.6f, 0.6f, 2.2f), raiz.transform, capa, color);
        cuerpo.isStatic = true;
        cabina.isStatic = true;
    }

    static Transform CrearZonaSeguraReal(Transform padreEdificio, Transform padreInteractuables, int capaInteractuable, PaletaMateriales mat)
    {
        Vector3 centro = new Vector3(-10f, 0f, -23f);

        GameObject marca = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marca.name = "MarcaPuntoEncuentro";
        marca.transform.SetParent(padreEdificio, false);
        marca.transform.position = centro + new Vector3(0f, 0.015f, 0f);
        marca.transform.localScale = new Vector3(11f, 0.03f, 9f);
        Object.DestroyImmediate(marca.GetComponent<Collider>());
        marca.GetComponent<Renderer>().sharedMaterial = mat.puntoEncuentro;

        GameObject zonaObj = new GameObject("ZonaSegura_PuntoEncuentro");
        zonaObj.transform.position = centro + new Vector3(0f, 1.5f, 0f);
        BoxCollider caja = zonaObj.AddComponent<BoxCollider>();
        caja.isTrigger = true;
        caja.size = new Vector3(12f, 4f, 10f);
        zonaObj.AddComponent<ZonaSegura>();

        GameObject punto = new GameObject("PuntoEncuentro");
        punto.transform.position = centro;

        GameObject totem = new GameObject("TotemPuntoEncuentro");
        totem.transform.SetParent(padreInteractuables, false);
        totem.transform.position = centro + new Vector3(0f, 0f, 4f);
        totem.layer = capaInteractuable;
        GameObject poste = CrearCaja("Poste", Vector3.zero, new Vector3(0.25f, 2.0f, 0.25f), totem.transform, capaInteractuable, mat.baranda);
        poste.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        GameObject cartel = CrearCaja("Cartel", Vector3.zero, new Vector3(2.6f, 0.9f, 0.12f), totem.transform, capaInteractuable, mat.puntoEncuentro);
        cartel.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        totem.AddComponent<PuntoEncuentroInteractuable>();
        Rotulo(totem.transform, "PUNTO DE\nENCUENTRO", centro + new Vector3(0f, 2.3f, 3.92f), Quaternion.identity, 0.055f);
        Rotulo(totem.transform, "PUNTO DE\nENCUENTRO", centro + new Vector3(0f, 2.3f, 4.08f), Quaternion.Euler(0f, 180f, 0f), 0.055f);
        return punto.transform;
    }

    // =====================================================================
    // LUCES, SEÑALES, PULSADORES, PUERTAS, EXTINTORES
    // =====================================================================

    static void ConstruirIluminacionReal(Transform padre, PaletaMateriales mat, List<Light> normales, List<Renderer> lamparas, List<Light> emergencia)
    {
        float[] xs = { -18f, -6f, 6f, 18f };
        for (int k = 0; k < Niveles; k++)
        {
            float yTecho = Y(k) + AlturaPared - 0.1f;
            float z = k == 0 ? -4f : 0f;
            for (int i = 0; i < xs.Length; i++)
                CrearLamparaNormal(padre, $"LuzNormal_N{k}_{i}", new Vector3(xs[i], yTecho, z), mat.lamparaEncendida, normales, lamparas);
            CrearLuzEmergencia(padre, $"LuzEmergencia_N{k}_Escalera", new Vector3(-10.5f, yTecho - 0.15f, 1f), emergencia);
            CrearLuzEmergencia(padre, $"LuzEmergencia_N{k}_Centro", new Vector3(4f, yTecho - 0.15f, z), emergencia);
            CrearLuzEmergencia(padre, $"LuzEmergencia_N{k}_Este", new Vector3(21f, yTecho - 0.15f, z), emergencia);
        }
    }

    static void ConstruirSenalesReal(Transform padre, PaletaMateriales mat, List<SenalSalida> senalesEscaleraInterior)
    {
        for (int k = 0; k < Niveles; k++)
        {
            float y = Y(k) + 2.85f;
            senalesEscaleraInterior.Add(CrearSenal(padre, $"Senal_EscaleraInterior_N{k}", new Vector3(-10.5f, y, 1.85f), Quaternion.identity, mat));
            if (k > 0)
                CrearSenal(padre, $"Senal_SalidaEmergencia_N{k}", new Vector3(23.75f, y + 0.35f, 0f), Quaternion.Euler(0f, 90f, 0f), mat);
        }
    }

    static void ConstruirPulsadoresReal(Transform padre, int capa, PaletaMateriales mat)
    {
        for (int k = 0; k < Niveles; k++)
        {
            Vector3 pos = k == 0 ? new Vector3(0.5f, 1.35f, 1.85f) : new Vector3(-5.2f, Y(k) + 1.35f, 1.85f);
            GameObject obj = new GameObject($"PulsadorAlarma_N{k}");
            obj.transform.SetParent(padre, false);
            obj.transform.position = pos;
            obj.layer = capa;

            GameObject caja = GameObject.CreatePrimitive(PrimitiveType.Cube);
            caja.name = "Caja";
            caja.transform.SetParent(obj.transform, false);
            caja.transform.localScale = new Vector3(0.32f, 0.38f, 0.14f);
            caja.layer = capa;
            caja.GetComponent<Renderer>().sharedMaterial = mat.baranda;

            GameObject boton = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boton.name = "Boton";
            boton.transform.SetParent(obj.transform, false);
            boton.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            boton.transform.localScale = new Vector3(0.22f, 0.24f, 0.1f);
            boton.layer = capa;
            Renderer rBoton = boton.GetComponent<Renderer>();
            rBoton.sharedMaterial = mat.pulsador;

            PulsadorAlarma pulsador = obj.AddComponent<PulsadorAlarma>();
            AsignarObjeto(pulsador, "botonVisual", rBoton);
        }
    }

    static void ConstruirPuertasCortafuegoReal(Transform padre, int capa, PaletaMateriales mat)
    {
        foreach (VanoPuerta v in vanosCortafuego)
            CrearPuertaCortafuego(padre, $"PuertaCortafuego_{v.nombre}", v.bisagra, v.angulo, capa, mat);
    }

    static void ConstruirPuertasAulasReal(Transform padre, PaletaMateriales mat)
    {
        foreach (VanoPuerta v in vanosAulas)
            CrearPuertaAula(padre, v.nombre, v.bisagra, v.ancho, AltoPuerta, v.angulo, mat);
        foreach (VanoPuerta v in vanosPasillo)
        {
            CrearPuertaAula(padre, v.nombre, v.bisagra, v.ancho, AltoPuerta, v.angulo, mat);
            Transform p = padre.Find(v.nombre);
            if (p != null) p.rotation = Quaternion.Euler(0f, -90f, 0f);   // la hoja queda a lo largo de Z
        }
    }

    static void ConstruirExtintoresReal(Transform padre, int capa, PaletaMateriales mat)
    {
        for (int k = 0; k < Niveles; k++)
        {
            Vector3 pos = k == 0 ? new Vector3(3f, 0f, 1.55f) : new Vector3(1.2f, Y(k), 1.55f);
            GameObject ext = new GameObject($"Extintor_N{k}");
            ext.transform.SetParent(padre, false);
            ext.transform.position = pos;
            ext.layer = capa;

            GameObject cilindro = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cilindro.name = "Cilindro";
            cilindro.transform.SetParent(ext.transform, false);
            cilindro.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            cilindro.transform.localScale = new Vector3(0.24f, 0.42f, 0.24f);
            cilindro.layer = capa;
            cilindro.GetComponent<Renderer>().sharedMaterial = mat.extintor;

            GameObject boquilla = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boquilla.name = "Boquilla";
            boquilla.transform.SetParent(ext.transform, false);
            boquilla.transform.localPosition = new Vector3(0.1f, 0.88f, 0f);
            boquilla.transform.localScale = new Vector3(0.22f, 0.1f, 0.1f);
            boquilla.layer = capa;
            boquilla.GetComponent<Renderer>().sharedMaterial = mat.baranda;

            ext.AddComponent<ExtintorRecogible>();
        }
    }

    // =====================================================================
    // FUEGO, HUMO, RUTA BLOQUEADA
    // =====================================================================

    static void ConstruirFuegosReal(Transform padre, List<Fuego> focosPropagacion)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabFuego);

        CrearFocoFuego(prefab, padre, "Fuego_Grande_LabRedes", new Vector3(15.8f, Y(3), 6.6f),
            encenderConIncendio: true, esGrande: true, escalaInicial: 1.75f, escalaMaxima: 2.1f, crecimiento: 0.015f);
        CrearFocoFuego(prefab, padre, "Fuego_Pequeno_PasilloP2", new Vector3(7f, Y(2), -0.6f),
            encenderConIncendio: true, esGrande: false, escalaInicial: 0.75f, escalaMaxima: 1.6f, crecimiento: 0.012f);
        CrearFocoFuego(prefab, padre, "Fuego_Pequeno_PasilloP1", new Vector3(5f, Y(1), 0.6f),
            encenderConIncendio: true, esGrande: false, escalaInicial: 0.75f, escalaMaxima: 1.6f, crecimiento: 0.012f);

        focosPropagacion.Add(CrearFocoFuego(prefab, padre, "Fuego_Prop_AulaP2", new Vector3(8.9f, Y(2), 6f),
            encenderConIncendio: false, esGrande: false, escalaInicial: 0.8f, escalaMaxima: 1.7f, crecimiento: 0.015f));
        focosPropagacion.Add(CrearFocoFuego(prefab, padre, "Fuego_Prop_PasilloP3", new Vector3(4f, Y(3), 0.5f),
            encenderConIncendio: false, esGrande: false, escalaInicial: 0.8f, escalaMaxima: 1.7f, crecimiento: 0.015f));
        focosPropagacion.Add(CrearFocoFuego(prefab, padre, "Fuego_Prop_AulaP1", new Vector3(12.8f, Y(1), -6f),
            encenderConIncendio: false, esGrande: true, escalaInicial: 1.6f, escalaMaxima: 2.0f, crecimiento: 0.015f));
        focosPropagacion.Add(CrearFocoFuego(prefab, padre, "Fuego_Prop_PasilloP4", new Vector3(6f, Y(4), 0.5f),
            encenderConIncendio: false, esGrande: false, escalaInicial: 0.8f, escalaMaxima: 1.7f, crecimiento: 0.015f));
    }

    static void ConstruirHumoEdificioReal(Transform padre, Material matHumo, List<ParticleSystem> emisores, List<int> pisosEmisores)
    {
        // Solo pisos cerrados (la planta baja es galería abierta). 4 x (80+80+60) = 880 partículas máximo.
        for (int k = 1; k < Niveles; k++)
        {
            float y = Y(k);
            emisores.Add(CrearEmisorHumoZona(padre, $"Humo_N{k}_PasilloOeste", new Vector3(-12f, y + 2.35f, 0f), new Vector3(22f, 0.9f, 3.2f), matHumo, 80));
            pisosEmisores.Add(k);
            emisores.Add(CrearEmisorHumoZona(padre, $"Humo_N{k}_PasilloEste", new Vector3(12f, y + 2.35f, 0f), new Vector3(22f, 0.9f, 3.2f), matHumo, 80));
            pisosEmisores.Add(k);
            emisores.Add(CrearEmisorHumoZona(padre, $"Humo_N{k}_Escalera", new Vector3(-10.5f, y + 2.3f, 5.5f), new Vector3(9f, 1.2f, 7f), matHumo, 60));
            pisosEmisores.Add(k);
        }
    }

    static void ConstruirRutaBloqueadaReal(Transform padre, Transform padreFuegos, PaletaMateriales mat, List<SenalSalida> senalesAfectadas)
    {
        // Un derrumbe tapa el pie de la escalera interior en planta baja: hay que bajar por la escalera de emergencia.
        Vector3 c = new Vector3(-13.75f, 0f, 5.5f);
        GameObject bloqueo = new GameObject("RutaBloqueada_EscaleraInterior");
        bloqueo.transform.SetParent(padre, false);
        bloqueo.transform.position = c;

        GameObject visual = new GameObject("DerrumbeVisual");
        visual.transform.SetParent(bloqueo.transform, false);
        GameObject viga = CrearCaja("VigaCaida", c + new Vector3(0f, 0.65f, 0f), new Vector3(1.4f, 1.3f, 5.5f), visual.transform, 0, mat.escombro);
        viga.isStatic = false;
        viga.transform.rotation = Quaternion.Euler(6f, 8f, -10f);
        GameObject e1 = CrearCaja("Escombro1", c + new Vector3(0.2f, 0.5f, -1.2f), new Vector3(1.1f, 1f, 1.1f), visual.transform, 0, mat.escombro);
        e1.isStatic = false;
        e1.transform.rotation = Quaternion.Euler(0f, 22f, 10f);
        GameObject e2 = CrearCaja("Escombro2", c + new Vector3(-0.2f, 0.6f, 1.2f), new Vector3(1.2f, 1.2f, 1f), visual.transform, 0, mat.escombro);
        e2.isStatic = false;
        e2.transform.rotation = Quaternion.Euler(-6f, -18f, -12f);

        NavMeshObstacle obstaculo = bloqueo.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = new Vector3(0f, 1.3f, 0f);
        obstaculo.size = new Vector3(2.6f, 2.8f, 7.0f);
        obstaculo.carving = true;
        obstaculo.carveOnlyStationary = false;
        obstaculo.enabled = false;   // RutaBloqueada lo enciende recién al derrumbarse

        GameObject prefabFuego = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabFuego);
        Fuego fuegoBloqueo = CrearFocoFuego(prefabFuego, padreFuegos, "Fuego_DerrumbeEscalera",
            c + new Vector3(0.3f, 0f, -1.6f), encenderConIncendio: false, esGrande: true,
            escalaInicial: 1.65f, escalaMaxima: 1.9f, crecimiento: 0.015f);

        RutaBloqueada ruta = bloqueo.AddComponent<RutaBloqueada>();
        AsignarFloat(ruta, "segundosTrasAlarma", 10f);
        AsignarObjeto(ruta, "visualDerrumbe", visual);
        AsignarObjeto(ruta, "obstaculoNavMesh", obstaculo);
        AsignarObjeto(ruta, "fuegoBloqueo", fuegoBloqueo);
        AsignarArrayObjetos(ruta, "senalesAfectadas", senalesAfectadas);
    }

    // =====================================================================
    // PERSONAS
    // =====================================================================

    static void ConstruirPersonasReal(Transform padre, Transform padrePuntos, Transform puntoEncuentro, PaletaMateriales mat)
    {
        GeneradorPersonasFICCT.PaletaPersonas paleta = GeneradorPersonasFICCT.PrepararPrefabsYMateriales(
            mat.chalecoAyuda, out GameObject prefabHombre, out GameObject prefabMujer);
        GameObject prefabRespaldo = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabPersona);
        System.Random rng = new System.Random(GeneradorPersonasFICCT.SemillaFija);

        Transform[] intermedios =
        {
            CrearPunto(padrePuntos, "Ruta_PieEscaleraInterior", new Vector3(-11f, 0f, -1f)),
            CrearPunto(padrePuntos, "Ruta_PieEscaleraEmergencia", new Vector3(29f, 0f, -8f)),
            CrearPunto(padrePuntos, "Ruta_Vereda", new Vector3(0f, 0f, -10.5f)),
            null
        };

        int contador = 0;
        for (int k = 0; k < Niveles; k++)
        {
            float y = Y(k);
            Vector3[] spawns = k == 0
                ? new[] { new Vector3(-19.5f, 0f, 4.2f), new Vector3(6f, 0f, 3.6f), new Vector3(12f, 0f, 6.2f), new Vector3(4f, 0f, -4f) }
                : new[] { new Vector3(-3f, y, 5f), new Vector3(3.3f, y, -5f), new Vector3(12.8f, y, -5f), new Vector3(8.9f, y, 5f) };

            foreach (Vector3 pos in spawns)
            {
                contador++;
                bool esMujer = contador % 2 == 0;
                GameObject prefab = (esMujer ? prefabMujer : prefabHombre) ?? prefabRespaldo;
                GameObject p = InstanciarPersona(prefab, padre, $"Persona_{contador:00}_N{k}", pos);
                GeneradorPersonasFICCT.AplicarVariacion(p, rng, paleta);

                NavMeshAgent agente = p.GetComponent<NavMeshAgent>();
                if (agente != null)
                {
                    agente.speed = 3.0f + ((contador * 37) % 16) * 0.1f;
                    agente.avoidancePriority = 35 + (contador % 30);
                }

                PersonaEvacuando ev = p.GetComponent<PersonaEvacuando>();
                AsignarObjeto(ev, "puntoEncuentro", puntoEncuentro);
                AsignarObjeto(ev, "puntoIntermedio", intermedios[contador % intermedios.Length]);
                AsignarBool(ev, "necesitaAyuda", false);
                AsignarFloat(ev, "retrasoReaccion", 0.35f + (contador % 6) * 0.38f);

                float zPasillo = k == 0 ? -3f : 0f;
                Transform wp1 = CrearPunto(padrePuntos, $"WP_{contador}_A", pos);
                Transform wp2 = CrearPunto(padrePuntos, $"WP_{contador}_B", new Vector3(pos.x, y, zPasillo));
                Transform wp3 = CrearPunto(padrePuntos, $"WP_{contador}_C", new Vector3(Mathf.Clamp(-pos.x * 0.5f + 4f, -12f, 20f), y, zPasillo));
                ActividadPersona act = p.AddComponent<ActividadPersona>();
                AsignarArrayObjetos(act, "puntosActividad", new[] { wp1, wp2, wp3 });
                AsignarFloat(act, "velocidadNormal", 1.35f + (contador % 4) * 0.15f);
            }
        }

        // Puntaje: estudiante 5, docente 10, decano 30.
        CrearPersonaNecesitada(prefabMujer ?? prefabRespaldo, padre, puntoEncuentro, "Persona_Desorientada_P1",
            new Vector3(9f, Y(1), -0.5f), "estudiante desorientada (Piso 1)", mat, rng, paleta, 5);
        CrearPersonaNecesitada(prefabHombre ?? prefabRespaldo, padre, puntoEncuentro, "Docente_Herido_P1",
            new Vector3(-17.15f, Y(1), 5.5f), "docente herido (Oficina, Piso 1)", mat, rng, paleta, 10);
        CrearPersonaNecesitada(prefabHombre ?? prefabRespaldo, padre, puntoEncuentro, "Persona_Atrapada_P2",
            new Vector3(3.3f, Y(2), 5.5f), "estudiante atrapado (Aula, Piso 2)", mat, rng, paleta, 5);
        CrearPersonaNecesitada(prefabHombre ?? prefabRespaldo, padre, puntoEncuentro, "Decano_P3",
            new Vector3(-17.25f, Y(3), 6f), "DECANO (Piso 3)", mat, rng, paleta, 30);
        PonerCaraDecano(padre.Find("Decano_P3"));
        CrearPersonaNecesitada(prefabHombre ?? prefabRespaldo, padre, puntoEncuentro, "Persona_Atrapada_P4",
            new Vector3(-19.5f, Y(4), 0f), "docente atrapado (Auditorio, Piso 4)", mat, rng, paleta, 10);
        CrearPersonaNecesitada(prefabMujer ?? prefabRespaldo, padre, puntoEncuentro, "Estudiante_Bano_P4",
            new Vector3(21.5f, Y(4), 4f), "estudiante atrapada (Baño, Piso 4)", mat, rng, paleta, 5);
    }

    // Si existe Assets/Textures/FICCT/Decano.(png|jpg), pone esa foto como cara del decano y le da traje oscuro.
    static void PonerCaraDecano(Transform decano)
    {
        if (decano == null) return;
        bool hayFoto = File.Exists("Assets/Textures/FICCT/Decano.png") || File.Exists("Assets/Textures/FICCT/Decano.jpg");

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material traje = GuardarMaterial("Mat_TrajeDecano", lit, new Color(0.08f, 0.08f, 0.1f), 0.3f);
        foreach (Renderer r in decano.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name;
            if (n == "Torso" || n == "Cadera" || n == "PiernaRopa" || n == "Manga")
                r.sharedMaterial = traje;
        }

        if (!hayFoto)
        {
            Debug.Log("[ConstructorFICCT] No hay foto del decano en Assets/Textures/FICCT/Decano.png (o .jpg): queda con cara genérica.");
            return;
        }
        CabezaRealistaDecano(decano);
    }

    // Cabeza modelada para el decano: elipsoide en dos mitades; la mitad delantera lleva la foto proyectada
    // (con bordes fundidos al tono de piel de la propia foto) y la trasera pelo arriba y piel en la nuca.
    // Además orejas, nariz, cuello del tono de la foto y cuello de camisa blanco.
    static void CabezaRealistaDecano(Transform decano)
    {
        Transform cabeza = null;
        foreach (Transform h in decano.GetComponentsInChildren<Transform>(true))
        {
            switch (h.name)
            {
                case "Cabeza": cabeza = h; break;
                case "OjoIzq": case "OjoDer": case "Cabello": case "CabelloTrasero": case "CaraDecano":
                    h.gameObject.SetActive(false); break;
            }
        }
        if (cabeza == null) return;
        string rutaFoto = File.Exists("Assets/Textures/FICCT/Decano.png") ? "Assets/Textures/FICCT/Decano.png" : "Assets/Textures/FICCT/Decano.jpg";
        if (!File.Exists(rutaFoto)) return;

        Texture2D foto = new Texture2D(2, 2);
        foto.LoadImage(File.ReadAllBytes(rutaFoto));
        Color piel = Promedio(foto, 0.22f, 0.40f, 0.12f) * 0.5f + Promedio(foto, 0.78f, 0.40f, 0.12f) * 0.5f;
        Color pelo = Promedio(foto, 0.5f, 0.95f, 0.06f);

        // Textura 1024x512: izquierda = frente (foto fundida), derecha = nuca (pelo arriba, piel abajo).
        const int H = 512;
        Texture2D tex = new Texture2D(H * 2, H, TextureFormat.RGB24, false);
        float escala = (float)foto.height / H;
        float anchoFoto = foto.width / escala;
        for (int y = 0; y < H; y++)
        {
            float v = y / (float)(H - 1);
            Color relleno = v > 0.62f ? pelo : Color.Lerp(piel, pelo, Mathf.InverseLerp(0.5f, 0.62f, v));
            for (int x = 0; x < H; x++)
            {
                float fx = (x - (H - anchoFoto) * 0.5f) / anchoFoto;
                Color c = relleno;
                if (fx >= 0f && fx <= 1f)
                {
                    Color f = foto.GetPixelBilinear(fx, v);
                    // Fundido elíptico hacia el borde (la foto queda centrada en la cara).
                    float dx = (fx - 0.5f) / 0.42f, dy = (v - 0.47f) / 0.55f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.95f, d));
                    Color fondo = Color.Lerp(piel, pelo, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.8f, v)));
                    c = Color.Lerp(fondo, f, a);
                }
                tex.SetPixel(x, y, c);
                float vNuca = v;
                tex.SetPixel(H + x, y, vNuca > 0.35f ? pelo : Color.Lerp(piel, pelo, Mathf.InverseLerp(0.25f, 0.35f, vNuca)));
            }
        }
        tex.Apply();
        string rutaTex = "Assets/Textures/FICCT/Decano_Cabeza.png";
        File.WriteAllBytes(rutaTex, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(foto);
        AssetDatabase.ImportAsset(rutaTex, ImportAssetOptions.ForceUpdate);
        TextureImporter imp = AssetImporter.GetAtPath(rutaTex) as TextureImporter;
        if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
        Texture2D texCabeza = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaTex);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material matCabeza = GuardarMaterial("Mat_CabezaDecano", lit, Color.white, 0.18f);
        if (matCabeza.HasProperty("_BaseMap")) matCabeza.SetTexture("_BaseMap", texCabeza);
        if (matCabeza.HasProperty("_MainTex")) matCabeza.SetTexture("_MainTex", texCabeza);
        EditorUtility.SetDirty(matCabeza);
        Material matPiel = GuardarMaterial("Mat_PielDecano", lit, piel, 0.15f);
        Material matCamisa = GuardarMaterial("Mat_CamisaDecano", lit, new Color(0.92f, 0.92f, 0.94f), 0.2f);

        // Malla de cabeza.
        Mesh malla = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Textures/FICCT/Decano_Cabeza.asset");
        if (malla == null)
        {
            malla = MallaCabeza();
            AssetDatabase.CreateAsset(malla, "Assets/Textures/FICCT/Decano_Cabeza.asset");
        }
        GameObject nueva = new GameObject("CabezaDecano");
        nueva.transform.SetParent(cabeza.parent, false);
        nueva.transform.localPosition = cabeza.localPosition + new Vector3(0f, 0.01f, 0f);
        nueva.transform.localScale = new Vector3(0.205f, 0.265f, 0.235f);
        nueva.AddComponent<MeshFilter>().sharedMesh = malla;
        nueva.AddComponent<MeshRenderer>().sharedMaterial = matCabeza;
        cabeza.GetComponent<Renderer>().enabled = false;

        Vector3 c0 = nueva.transform.localPosition;
        ParteDecano("OrejaIzq", PrimitiveType.Sphere, cabeza.parent, c0 + new Vector3(-0.103f, -0.005f, 0f), new Vector3(0.028f, 0.062f, 0.045f), matPiel);
        ParteDecano("OrejaDer", PrimitiveType.Sphere, cabeza.parent, c0 + new Vector3(0.103f, -0.005f, 0f), new Vector3(0.028f, 0.062f, 0.045f), matPiel);
        // ParteDecano("Nariz", PrimitiveType.Sphere, cabeza.parent, c0 + new Vector3(0f, -0.028f, 0.112f), new Vector3(0.032f, 0.05f, 0.03f), matPiel);
        // ParteDecano("CuelloCamisa", PrimitiveType.Cube, cabeza.parent, new Vector3(0f, 1.415f, 0.055f), new Vector3(0.15f, 0.05f, 0.03f), matCamisa);
        foreach (Renderer r in decano.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "Cuello" || r.name == "Antebrazo" || r.name == "Mano") r.sharedMaterial = matPiel;
        }
    }

    static void ParteDecano(string nombre, PrimitiveType tipo, Transform padre, Vector3 pos, Vector3 escala, Material mat)
    {
        GameObject o = GameObject.CreatePrimitive(tipo);
        o.name = nombre;
        Object.DestroyImmediate(o.GetComponent<Collider>());
        o.transform.SetParent(padre, false);
        o.transform.localPosition = pos;
        o.transform.localScale = escala;
        o.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Color Promedio(Texture2D t, float u, float v, float radio)
    {
        Color suma = Color.black;
        int n = 0;
        for (float a = -radio; a <= radio; a += radio / 4f)
            for (float b = -radio; b <= radio; b += radio / 4f)
            {
                suma += t.GetPixelBilinear(Mathf.Clamp01(u + a * 0.5f), Mathf.Clamp01(v + b * 0.5f));
                n++;
            }
        return suma / Mathf.Max(1, n);
    }

    // Elipsoide unitario (radio 0.5) en dos mitades con UV independientes:
    // frente (z >= 0): proyección frontal a la mitad izquierda de la textura; nuca: mitad derecha.
    static Mesh MallaCabeza()
    {
        const int lon = 24, lat = 24;
        List<Vector3> v = new List<Vector3>();
        List<Vector3> n = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tri = new List<int>();
        for (int mitad = 0; mitad < 2; mitad++)
        {
            int b = v.Count;
            for (int j = 0; j <= lat; j++)
            {
                float phi = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, j / (float)lat);
                for (int i = 0; i <= lon; i++)
                {
                    float th = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, i / (float)lon) + (mitad == 1 ? Mathf.PI : 0f);
                    Vector3 p = new Vector3(Mathf.Cos(phi) * Mathf.Sin(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Cos(th)) * 0.5f;
                    // Mentón un poco más angosto y frente/mandíbula algo más planas, para que parezca cabeza y no pelota.
                    if (p.y < 0f) { p.x *= 1f + p.y * 0.35f; }
                    if (p.z > 0f) { p.z *= 0.94f; }
                    v.Add(p);
                    n.Add(p.normalized);
                    float u = p.x + 0.5f;
                    float vv = p.y + 0.5f;
                    uv.Add(mitad == 0 ? new Vector2(u * 0.5f, vv) : new Vector2(0.5f + (1f - u) * 0.5f, vv));
                }
            }
            for (int j = 0; j < lat; j++)
            {
                for (int i = 0; i < lon; i++)
                {
                    int a = b + j * (lon + 1) + i, c = a + 1, d = a + lon + 1, e = d + 1;
                    AgregarTri(tri, v, a, d, c);
                    AgregarTri(tri, v, c, d, e);
                }
            }
        }
        Mesh m = new Mesh { name = "CabezaDecano" };
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // Agrega el triángulo con el orden que deja su cara hacia afuera.
    static void AgregarTri(List<int> tri, List<Vector3> v, int a, int b, int c)
    {
        Vector3 nor = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        Vector3 centro = (v[a] + v[b] + v[c]) / 3f;
        if (nor.sqrMagnitude < 1e-12f) return;
        if (Vector3.Dot(nor, centro) >= 0f) tri.AddRange(new[] { a, b, c });
        else tri.AddRange(new[] { a, c, b });
    }

    // Red de seguridad: muros invisibles y techo invisible alrededor de todo el predio.
    static void ConstruirPerimetroReal()
    {
        GameObject raiz = new GameObject("PerimetroSeguro");
        const float alto = 30f;
        const float yC = 10f;
        CrearBarreraInvisible(raiz.transform, "Norte", new Vector3(0f, yC, 21.5f), new Vector3(84f, alto, 1f));
        CrearBarreraInvisible(raiz.transform, "Sur", new Vector3(0f, yC, -41.5f), new Vector3(84f, alto, 1f));
        CrearBarreraInvisible(raiz.transform, "Este", new Vector3(41.5f, yC, -10f), new Vector3(1f, alto, 64f));
        CrearBarreraInvisible(raiz.transform, "Oeste", new Vector3(-41.5f, yC, -10f), new Vector3(1f, alto, 64f));
        CrearBarreraInvisible(raiz.transform, "Cielo", new Vector3(0f, yC + alto * 0.5f + 0.5f, -10f), new Vector3(84f, 1f, 64f));
    }
}
