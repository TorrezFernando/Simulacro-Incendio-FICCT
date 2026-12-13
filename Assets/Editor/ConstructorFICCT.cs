using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Genera de forma completa e idempotente la escena Assets/Scenes/FICCT.unity
// con edificio de 4 pisos, 2 escaleras tipo rampa, patio, NavMesh, 24 personas,
// fuegos, propagación, extintores, pulsadores, puertas cortafuego, ruta bloqueada,
// señales con Shader Graph, luces de emergencia, jugador, HUD y pantalla de resultados.
public static partial class ConstructorFICCT
{
    const string RutaEscena = "Assets/Scenes/FICCT.unity";
    const string RutaNavMesh = "Assets/Scenes/FICCT_NavMesh.asset";
    const string CarpetaMateriales = "Assets/Materials/FICCT";
    const string RutaShaderSenal = "Assets/Shaders/SenalSalida.shadergraph";
    const string RutaPrefabPersona = "Assets/Prefabs/Persona.prefab";
    const string RutaPrefabFuego = "Assets/Prefabs/Fuego.prefab";
    const string RutaAudioAlarma = "Assets/Audio/Alarma.wav";
    const string RutaAudioFuego = "Assets/Audio/Fuego.wav";

    const int Pisos = 4;
    const float AlturaPiso = 3.5f;
    const float GrosorLosa = 0.2f;
    const float GrosorPared = 0.2f;
    const float AlturaPared = AlturaPiso - GrosorLosa; // 3.3 m

    struct PaletaMateriales
    {
        public Material piso;
        public Material pared;
        public Material paredExterior;
        public Material rampa;
        public Material baranda;
        public Material patio;
        public Material puntoEncuentro;
        public Material mueble;
        public Material pcPantalla;
        public Material puerta;
        public Material puertaMadera;
        public Material pulsador;
        public Material extintor;
        public Material escombro;
        public Material lamparaEncendida;
        public Material lamparaApagada;
        public Material senalSalida;
        public Material chalecoAyuda;
        public Material indicadorAyuda;
        public Material espuma;
        public Material particulaFuego;
        public Material particulaHumo;
    }

    [MenuItem("FICCT/Construir escenario")]
    public static void Construir()
    {
        Scene escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        int capaEscenario = ObtenerCapa("Escenario", 0);
        int capaJugador = ObtenerCapa("Jugador", 0);
        int capaInteractuable = ObtenerCapa("Interactuable", 0);

        IniciarMallas();
        PaletaMateriales mat = CrearMateriales();

        // Iluminación base y sol.
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.58f, 0.6f, 0.65f, 1f);
        RenderSettings.ambientIntensity = 1f;
        ConfigurarAmbiente();
        RenderSettings.fog = false;

        Light sol = CrearSol();

        // Contenedores de escena.
        GameObject raizEdificio = new GameObject("EdificioFICCT");
        GameObject raizPuertasAulas = new GameObject("PuertasAulas");
        NavMeshModifier modPuertasAulas = raizPuertasAulas.AddComponent<NavMeshModifier>();
        modPuertasAulas.ignoreFromBuild = true;
        GameObject raizInteractuables = new GameObject("Interactuables");
        GameObject raizSenales = new GameObject("SenalesSalida");
        GameObject raizLuces = new GameObject("Iluminacion");
        GameObject raizFuegos = new GameObject("Fuegos");
        GameObject raizHumo = new GameObject("HumoEdificio");
        GameObject raizPersonas = new GameObject("Personas");
        GameObject raizPuntos = new GameObject("PuntosNavegacion");
        GameObject raizSistemas = new GameObject("SistemasEmergencia");

        // 1. Geometría del edificio FICCT (4 pisos, aulas, laboratorios, 2 escaleras, 2 salidas, patio).
        ConstruirEdificioReal(raizEdificio.transform, capaEscenario, mat);

        // 2. Hornear NavMesh sobre la estructura estática del edificio y patio.
        HornearNavMesh(capaEscenario);

        // 3. Punto de encuentro y ZonaSegura en el patio.
        Transform puntoEncuentro = CrearZonaSeguraReal(raizEdificio.transform, raizInteractuables.transform, capaInteractuable, mat);

        // 4. Luces normales y de emergencia.
        List<Light> lucesNormales = new List<Light>();
        List<Renderer> lamparasNormales = new List<Renderer>();
        List<Light> lucesEmergencia = new List<Light>();
        ConstruirIluminacionReal(raizLuces.transform, mat, lucesNormales, lamparasNormales, lucesEmergencia);

        // 5. Señales de salida con material Shader Graph.
        List<SenalSalida> senalesSalidaPrincipal = new List<SenalSalida>();
        ConstruirSenalesReal(raizSenales.transform, mat, senalesSalidaPrincipal);

        // 6. Pulsadores de alarma, puertas cortafuego, puertas de aulas y extintores.
        ConstruirPulsadoresReal(raizInteractuables.transform, capaInteractuable, mat);
        ConstruirPuertasCortafuegoReal(raizInteractuables.transform, capaInteractuable, mat);
        ConstruirPuertasAulasReal(raizPuertasAulas.transform, mat);
        ConstruirPerimetroReal();
        ConstruirExtintoresReal(raizInteractuables.transform, capaInteractuable, mat);

        // 7. Fuegos iniciales, propagación, humo en pasillos/escaleras y ruta bloqueada (Salida Principal).
        List<Fuego> focosPropagacion = new List<Fuego>();
        ConstruirFuegosReal(raizFuegos.transform, focosPropagacion);
        List<ParticleSystem> emisoresHumo = new List<ParticleSystem>();
        List<int> pisosEmisoresHumo = new List<int>();
        ConstruirHumoEdificioReal(raizHumo.transform, mat.particulaHumo, emisoresHumo, pisosEmisoresHumo);
        ConstruirRutaBloqueadaReal(raizInteractuables.transform, raizFuegos.transform, mat, senalesSalidaPrincipal);

        // 8. Personas (24 en total: 20 con actividad normal + evacuación variada, 1 desorientada, 3 atrapadas/heridas).
        ConstruirPersonasReal(raizPersonas.transform, raizPuntos.transform, puntoEncuentro, mat);

        // 9. Jugador + HUD + Pantalla de resultados + EventSystem.
        GameObject jugador = CrearJugador(capaJugador, mat, out ControladorPrimeraPersona controlador,
            out SaludJugador salud, out InteraccionJugador interaccion,
            out ExtintorJugador extintorJugador, out DanoHumo danoHumo);

        CrearInterfaz(salud, controlador, interaccion, extintorJugador, danoHumo,
            out PantallaResultados pantallaResultados, out RawImage vinetaHumo);

        // 10. Sistemas de emergencia y gestor del simulacro.
        ConfigurarSistemas(raizSistemas, sol, lucesNormales, lamparasNormales, lucesEmergencia,
            mat.lamparaApagada, mat.particulaHumo, focosPropagacion, emisoresHumo, pisosEmisoresHumo,
            vinetaHumo, salud, controlador, interaccion, extintorJugador, pantallaResultados);

        // Guardar escena y ponerla primera en Build Settings.
        AsegurarCarpeta("Assets/Scenes");
        EditorSceneManager.SaveScene(escena, RutaEscena);
        AgregarEscenaPrimeraEnBuildSettings(RutaEscena);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[ConstructorFICCT] Escena creada correctamente en {RutaEscena} (jugador en {jugador.transform.position}).");
    }

    // -------------------------------------------------------------------------
    // MATERIALES
    // -------------------------------------------------------------------------

    static PaletaMateriales CrearMateriales()
    {
        AsegurarCarpeta(CarpetaMateriales);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;
        Shader particulas = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlit;
        Shader shaderSenal = AssetDatabase.LoadAssetAtPath<Shader>(RutaShaderSenal)
            ?? Shader.Find("FICCT/SenalSalida")
            ?? Shader.Find("Shader Graphs/SenalSalida")
            ?? unlit;

        PaletaMateriales m = new PaletaMateriales
        {
            piso = GuardarMaterial("Mat_Piso", lit, new Color(0.76f, 0.75f, 0.72f), 0.25f),
            pared = GuardarMaterial("Mat_Pared", lit, new Color(0.89f, 0.88f, 0.84f), 0.15f),
            paredExterior = GuardarMaterial("Mat_ParedExterior", lit, new Color(0.93f, 0.93f, 0.91f), 0.2f),   // blanco, como la FICCT real
            rampa = GuardarMaterial("Mat_Rampa", lit, new Color(0.55f, 0.57f, 0.6f), 0.3f),
            baranda = GuardarMaterial("Mat_Baranda", lit, new Color(0.28f, 0.31f, 0.35f), 0.5f),
            patio = GuardarMaterial("Mat_Patio", lit, new Color(0.42f, 0.45f, 0.42f), 0.1f),
            puntoEncuentro = GuardarMaterial("Mat_PuntoEncuentro", lit, new Color(0.14f, 0.62f, 0.24f), 0.2f),
            mueble = GuardarMaterial("Mat_Mueble", lit, new Color(0.52f, 0.37f, 0.24f), 0.2f),
            pcPantalla = GuardarMaterialEmisivo("Mat_PcPantalla", lit, new Color(0.12f, 0.28f, 0.45f), new Color(0.15f, 0.45f, 0.8f)),
            puerta = GuardarMaterial("Mat_PuertaCortafuego", lit, new Color(0.58f, 0.16f, 0.14f), 0.35f),
            puertaMadera = GuardarMaterial("Mat_PuertaMadera", lit, new Color(0.46f, 0.28f, 0.14f), 0.28f),
            pulsador = GuardarMaterialEmisivo("Mat_Pulsador", lit, new Color(0.85f, 0.12f, 0.1f), new Color(0.6f, 0.05f, 0.05f)),
            extintor = GuardarMaterial("Mat_Extintor", lit, new Color(0.82f, 0.1f, 0.1f), 0.6f),
            escombro = GuardarMaterial("Mat_Escombro", lit, new Color(0.32f, 0.3f, 0.28f), 0.1f),
            lamparaEncendida = GuardarMaterialEmisivo("Mat_LamparaEncendida", lit, Color.white, new Color(1f, 0.98f, 0.9f) * 1.4f),
            lamparaApagada = GuardarMaterial("Mat_LamparaApagada", lit, new Color(0.2f, 0.2f, 0.22f), 0.1f),
            senalSalida = GuardarMaterialSenal("Mat_SenalSalida", shaderSenal),
            chalecoAyuda = GuardarMaterial("Mat_ChalecoAyuda", lit, new Color(0.95f, 0.5f, 0.05f), 0.25f),
            indicadorAyuda = GuardarMaterial("Mat_IndicadorAyuda", unlit, new Color(1f, 0.65f, 0.05f), 0f),
            espuma = GuardarMaterial("Mat_EspumaExtintor", particulas, new Color(0.92f, 0.96f, 1f, 0.85f), 0f),
            particulaFuego = GuardarMaterial("Mat_ParticulaFuego", particulas, new Color(1f, 0.45f, 0.08f, 0.85f), 0f),
            particulaHumo = GuardarMaterialParticulaHumo("Mat_ParticulaHumo", particulas)
        };

        AplicarTextura(m.piso, "baldosa", 1f);
        AplicarTextura(m.pared, "yeso", 0.5f);
        AplicarTextura(m.paredExterior, "hormigon", 0.5f);
        AplicarTextura(m.rampa, "hormigon", 1f);
        AplicarTextura(m.patio, "adoquin", 0.5f);
        AplicarTextura(m.mueble, "madera", 1f);
        AplicarTextura(m.puertaMadera, "madera", 0.8f);
        AplicarTextura(m.escombro, "hormigon", 1f);
        return m;
    }

    static Material GuardarMaterial(string nombre, Shader shader, Color color, float suavidad)
    {
        string ruta = $"{CarpetaMateriales}/{nombre}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        else
        {
            mat.shader = shader;
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", suavidad);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material GuardarMaterialEmisivo(string nombre, Shader shader, Color baseColor, Color emision)
    {
        Material mat = GuardarMaterial(nombre, shader, baseColor, 0.2f);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emision);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material GuardarMaterialSenal(string nombre, Shader shader)
    {
        string ruta = $"{CarpetaMateriales}/{nombre}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        else
        {
            mat.shader = shader;
        }
        if (mat.HasProperty("_ColorEstado")) mat.SetColor("_ColorEstado", new Color(0.05f, 0.78f, 0.22f, 1f));
        if (mat.HasProperty("_Velocidad")) mat.SetFloat("_Velocidad", 3f);
        if (mat.HasProperty("_Parpadeo")) mat.SetFloat("_Parpadeo", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material GuardarMaterialParticulaHumo(string nombre, Shader shader)
    {
        string ruta = $"{CarpetaMateriales}/{nombre}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        else
        {
            mat.shader = shader;
        }
        GestorHumo.ConfigurarMaterialTransparente(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // -------------------------------------------------------------------------
    // EDIFICIO DE 4 PISOS + 2 ESCALERAS + AULAS + LABORATORIOS + PATIO
    // -------------------------------------------------------------------------

    static void ConstruirEdificio(Transform padre, int capa, PaletaMateriales mat)
    {
        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AlturaPiso;
            GameObject contPiso = new GameObject($"Piso_{piso + 1}");
            contPiso.transform.SetParent(padre, false);
            Transform t = contPiso.transform;

            // Losa central (aulas + pasillo: X -12..+12, Z -10..+10).
            if (piso == 0)
            {
                CrearCaja("LosaCentral", new Vector3(0f, y - GrosorLosa * 0.5f, 0f),
                    new Vector3(24f, GrosorLosa, 20f), t, capa, mat.piso);
            }
            else
            {
                // En los pisos 2 a 4 la losa son baldosas de 4x4 m: DerrumbeEstructural hunde algunas durante la emergencia.
                for (int ix = 0; ix < 6; ix++)
                {
                    for (int iz = 0; iz < 5; iz++)
                    {
                        CrearCaja($"LosaFragil_{piso + 1}_{ix}_{iz}",
                            new Vector3(-10f + 4f * ix, y - GrosorLosa * 0.5f, -8f + 4f * iz),
                            new Vector3(3.98f, GrosorLosa, 3.98f), t, capa, mat.piso);
                    }
                }
            }

            // Escaleras Oeste (principal) y Este (emergencia).
            ConstruirEscaleraPiso(t, piso, y, -1f, capa, mat);
            ConstruirEscaleraPiso(t, piso, y, 1f, capa, mat);

            // Pared exterior Norte (Z = +10, X = -12..+12).
            CrearCaja("ParedNorte", new Vector3(0f, y + AlturaPared * 0.5f, 10f),
                new Vector3(24f, AlturaPared, GrosorPared), t, capa, mat.paredExterior);

            // Pared exterior Sur (Z = -10, X = -12..+12). En Piso 1 tiene la Salida Principal de 3.2 m.
            if (piso == 0)
            {
                CrearParedConVanoZ("ParedSur_SalidaPrincipal", -12f, 12f, -10f, y, 0f, 3.2f, 2.6f, t, capa, mat.paredExterior);
            }
            else
            {
                CrearCaja("ParedSur", new Vector3(0f, y + AlturaPared * 0.5f, -10f),
                    new Vector3(24f, AlturaPared, GrosorPared), t, capa, mat.paredExterior);
            }

            // Divisiones entre aulas (X = -4 y X = +4).
            CrearCaja("DivSur_Oeste", new Vector3(-4f, y + AlturaPared * 0.5f, -6f),
                new Vector3(GrosorPared, AlturaPared, 8f), t, capa, mat.pared);
            CrearCaja("DivSur_Este", new Vector3(4f, y + AlturaPared * 0.5f, -6f),
                new Vector3(GrosorPared, AlturaPared, 8f), t, capa, mat.pared);
            CrearCaja("DivNorte_Oeste", new Vector3(-4f, y + AlturaPared * 0.5f, 6f),
                new Vector3(GrosorPared, AlturaPared, 8f), t, capa, mat.pared);
            CrearCaja("DivNorte_Este", new Vector3(4f, y + AlturaPared * 0.5f, 6f),
                new Vector3(GrosorPared, AlturaPared, 8f), t, capa, mat.pared);

            // Paredes del pasillo (Z = -2 y Z = +2) con puertas de 2.0 m de ancho por aula.
            float[] centrosBays = { -8f, 0f, 8f };
            for (int b = 0; b < centrosBays.Length; b++)
            {
                float cx = centrosBays[b];
                // Ala Sur: en Piso 1 el centro (-4..+4) es Hall abierto hacia Salida Principal.
                if (!(piso == 0 && b == 1))
                {
                    CrearParedConVanoZ($"ParedPasilloSur_{b + 1}", cx - 4f, cx + 4f, -2f, y, cx, 2.0f, 2.5f, t, capa, mat.pared);
                }
                // Ala Norte: todas las aulas tienen puerta de 2.0 m.
                CrearParedConVanoZ($"ParedPasilloNorte_{b + 1}", cx - 4f, cx + 4f, 2f, y, cx, 2.0f, 2.5f, t, capa, mat.pared);
            }

            // Mobiliario simple de aulas y laboratorios (respetando pasillos y puertas).
            ConstruirMobiliarioPiso(t, piso, y, capa, mat);
        }

        // Techo del edificio (y = 14.0).
        CrearCaja("TechoEdificio", new Vector3(0f, Pisos * AlturaPiso + GrosorLosa * 0.5f, 0f),
            new Vector3(36.4f, GrosorLosa, 20.4f), padre, capa, mat.paredExterior);

        // Patio Sur (X = -24..+24, Z = -32..-10) y muros perimetrales para impedir salir del escenario.
        GameObject contPatio = new GameObject("PatioYPerimetro");
        contPatio.transform.SetParent(padre, false);
        Transform tp = contPatio.transform;

        CrearCaja("PisoPatio", new Vector3(0f, -GrosorLosa * 0.5f, -21f),
            new Vector3(48f, GrosorLosa, 22f), tp, capa, mat.patio);

        float altoCerco = 2.8f;
        CrearCaja("CercoSur", new Vector3(0f, altoCerco * 0.5f, -32f), new Vector3(48.4f, altoCerco, 0.3f), tp, capa, mat.paredExterior);
        CrearCaja("CercoOeste", new Vector3(-24f, altoCerco * 0.5f, -21f), new Vector3(0.3f, altoCerco, 22.4f), tp, capa, mat.paredExterior);
        CrearCaja("CercoEste", new Vector3(24f, altoCerco * 0.5f, -21f), new Vector3(0.3f, altoCerco, 22.4f), tp, capa, mat.paredExterior);
        CrearCaja("CierrePatioOeste", new Vector3(-21f, altoCerco * 0.5f, -10f), new Vector3(6.2f, altoCerco, 0.3f), tp, capa, mat.paredExterior);
        CrearCaja("CierrePatioEste", new Vector3(21f, altoCerco * 0.5f, -10f), new Vector3(6.2f, altoCerco, 0.3f), tp, capa, mat.paredExterior);
    }

    static void ConstruirEscaleraPiso(Transform padre, int piso, float y, float lado, int capa, PaletaMateriales mat)
    {
        // lado = -1: Escalera Principal Oeste (-18..-12). lado = +1: Escalera de Emergencia Este (+12..+18).
        string prefijo = lado < 0 ? "EscOeste" : "EscEste";
        float xInterno = lado * 13.5f;   // descanso conectado al pasillo (3 m ancho)
        float xRampa = lado * 16.5f;     // carril de rampa (3 m ancho)
        float xBorde = lado * 18f;       // muro exterior
        float xPasillo = lado * 12f;     // muro divisor con el cuerpo central
        float xBaranda = lado * 15f;     // baranda entre descanso y rampa

        // Descansos: pasillo lateral + norte + sur.
        CrearCaja($"{prefijo}_DescansoLateral", new Vector3(xInterno, y - GrosorLosa * 0.5f, 0f),
            new Vector3(3f, GrosorLosa, 20f), padre, capa, mat.piso);
        CrearCaja($"{prefijo}_DescansoNorte", new Vector3(xRampa, y - GrosorLosa * 0.5f, 7.5f),
            new Vector3(3f, GrosorLosa, 5f), padre, capa, mat.piso);
        CrearCaja($"{prefijo}_DescansoSur", new Vector3(xRampa, y - GrosorLosa * 0.5f, -7.5f),
            new Vector3(3f, GrosorLosa, 5f), padre, capa, mat.piso);

        // Baranda lateral junto al hueco de la rampa para evitar caídas accidentales.
        // En la planta baja no hay hueco debajo, así que no lleva esta baranda.
        if (piso > 0)
        {
            CrearCaja($"{prefijo}_Baranda", new Vector3(xBaranda, y + 0.55f, 0f),
                new Vector3(0.15f, 1.1f, 10f), padre, capa, mat.baranda);
        }

        // En el último piso cerramos el borde sur del hueco de rampa (no hay rampa que suba desde allí).
        if (piso == Pisos - 1)
        {
            CrearCaja($"{prefijo}_BarandaTope", new Vector3(xRampa, y + 0.55f, -5f),
                new Vector3(3f, 1.1f, 0.15f), padre, capa, mat.baranda);
        }
        else
        {
            // Rampa continua desde Z = -5 (y) hasta Z = +5 (y + 3.5). Pendiente = 19.29 grados (<= 35).
            float corrida = 10f;
            float largo = Mathf.Sqrt(corrida * corrida + AlturaPiso * AlturaPiso) + 0.3f;
            float angulo = Mathf.Atan2(AlturaPiso, corrida) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(-angulo, 0f, 0f);
            Vector3 normal = rot * Vector3.up;
            Vector3 centroSuperior = new Vector3(xRampa, y + AlturaPiso * 0.5f, 0f);
            Vector3 pos = centroSuperior - normal * (GrosorLosa * 0.5f);

            GameObject rampa = CrearCaja($"{prefijo}_Rampa", pos, new Vector3(2.9f, GrosorLosa, largo), padre, capa, mat.rampa);
            rampa.transform.rotation = rot;

            // Baranda inclinada en el lado abierto de la rampa (el del descanso lateral): evita caerse mientras se sube o se baja.
            Vector3 superficie = pos + normal * (GrosorLosa * 0.5f);
            Vector3 posBaranda = new Vector3(xBaranda, superficie.y, superficie.z) + normal * 0.55f;
            GameObject barandaRampa = CrearCaja($"{prefijo}_BarandaRampa", posBaranda, new Vector3(0.15f, 1.1f, largo), padre, capa, mat.baranda);
            barandaRampa.transform.rotation = rot;
        }

        // Muros de cierre de la caja de escalera.
        CrearCaja($"{prefijo}_MuroExt", new Vector3(xBorde, y + AlturaPared * 0.5f, 0f),
            new Vector3(GrosorPared, AlturaPared, 20f), padre, capa, mat.paredExterior);
        CrearCaja($"{prefijo}_MuroNorte", new Vector3(lado * 15f, y + AlturaPared * 0.5f, 10f),
            new Vector3(6f, AlturaPared, GrosorPared), padre, capa, mat.paredExterior);

        // Muro Sur de la escalera: en Escalera Este Piso 1 va la SALIDA DE EMERGENCIA (3.0 m libre).
        if (piso == 0 && lado > 0f)
        {
            CrearParedConVanoZ($"{prefijo}_SalidaEmergencia", 12f, 18f, -10f, y, 15f, 3.0f, 2.6f, padre, capa, mat.paredExterior);
        }
        else
        {
            CrearCaja($"{prefijo}_MuroSur", new Vector3(lado * 15f, y + AlturaPared * 0.5f, -10f),
                new Vector3(6f, AlturaPared, GrosorPared), padre, capa, mat.paredExterior);
        }

        // Muro interior entre escalera y aulas, dejando abierto el paso del pasillo (Z = -2..+2 -> 4 m).
        CrearCaja($"{prefijo}_MuroIntSur", new Vector3(xPasillo, y + AlturaPared * 0.5f, -6f),
            new Vector3(GrosorPared, AlturaPared, 8f), padre, capa, mat.pared);
        CrearCaja($"{prefijo}_MuroIntNorte", new Vector3(xPasillo, y + AlturaPared * 0.5f, 6f),
            new Vector3(GrosorPared, AlturaPared, 8f), padre, capa, mat.pared);
    }

    static void ConstruirMobiliarioPiso(Transform padre, int piso, float y, int capa, PaletaMateriales mat)
    {
        // Laboratorio de Sistemas en Piso 1 (Ala Norte centro: X -4..+4, Z +2..+10)
        // y Laboratorio de Redes en Piso 2 (Ala Sur Este: X +4..+12, Z -10..-2).
        if (piso == 0)
        {
            CrearMesasLaboratorio(padre, new Vector3(0f, y, 6.5f), capa, mat);
        }
        else if (piso == 1)
        {
            CrearMesasLaboratorio(padre, new Vector3(8f, y, -6.5f), capa, mat);
        }

        // Mesas simples en dos aulas por piso para dar identidad visual sin estorbar rutas.
        CrearCaja("MesaAula_Oeste", new Vector3(-9.5f, y + 0.4f, -8.2f), new Vector3(2.4f, 0.8f, 0.8f), padre, capa, mat.mueble);
        CrearCaja("MesaAula_Norte", new Vector3(9.5f, y + 0.4f, 8.2f), new Vector3(2.4f, 0.8f, 0.8f), padre, capa, mat.mueble);
    }

    static void CrearMesasLaboratorio(Transform padre, Vector3 centro, int capa, PaletaMateriales mat)
    {
        float[] offsetsZ = { -1.2f, 1.2f };
        for (int i = 0; i < offsetsZ.Length; i++)
        {
            Vector3 pMesa = centro + new Vector3(0f, 0.4f, offsetsZ[i]);
            CrearCaja($"MesaLab_{i + 1}", pMesa, new Vector3(3.6f, 0.8f, 0.9f), padre, capa, mat.mueble);

            for (int m = -1; m <= 1; m++)
            {
                Vector3 pMon = pMesa + new Vector3(m * 1.1f, 0.62f, 0f);
                CrearCaja($"Monitor_{i + 1}_{m + 2}", pMon, new Vector3(0.55f, 0.4f, 0.08f), padre, capa, mat.pcPantalla);
            }
        }
    }

    static void CrearParedConVanoZ(string nombre, float xMin, float xMax, float z, float y,
        float xCentroVano, float anchoVano, float altoVano, Transform padre, int capa, Material mat)
    {
        float izqFin = xCentroVano - anchoVano * 0.5f;
        float derIni = xCentroVano + anchoVano * 0.5f;

        if (izqFin > xMin + 0.05f)
        {
            float ancho = izqFin - xMin;
            CrearCaja($"{nombre}_Izq", new Vector3(xMin + ancho * 0.5f, y + AlturaPared * 0.5f, z),
                new Vector3(ancho, AlturaPared, GrosorPared), padre, capa, mat);
        }
        if (xMax > derIni + 0.05f)
        {
            float ancho = xMax - derIni;
            CrearCaja($"{nombre}_Der", new Vector3(derIni + ancho * 0.5f, y + AlturaPared * 0.5f, z),
                new Vector3(ancho, AlturaPared, GrosorPared), padre, capa, mat);
        }
        float altoDintel = AlturaPared - altoVano;
        if (altoDintel > 0.05f)
        {
            CrearCaja($"{nombre}_Dintel", new Vector3(xCentroVano, y + altoVano + altoDintel * 0.5f, z),
                new Vector3(anchoVano, altoDintel, GrosorPared), padre, capa, mat);
        }
    }

    // Red de seguridad mínima: muros invisibles alrededor de todo el conjunto (edificio + patio) y un suelo
    // exterior bajo la escena, para que nadie salga del mapa ni caiga al vacío. Se crea DESPUÉS del horneado del NavMesh.
    static void ConstruirPerimetroSeguro()
    {
        GameObject raiz = new GameObject("PerimetroSeguro");
        const float alto = 26f;
        const float yCentro = 8f;
        CrearBarreraInvisible(raiz.transform, "Norte", new Vector3(0f, yCentro, 11.6f), new Vector3(54f, alto, 1f));
        CrearBarreraInvisible(raiz.transform, "Sur", new Vector3(0f, yCentro, -33.6f), new Vector3(54f, alto, 1f));
        CrearBarreraInvisible(raiz.transform, "Este", new Vector3(26.6f, yCentro, -11f), new Vector3(1f, alto, 46f));
        CrearBarreraInvisible(raiz.transform, "Oeste", new Vector3(-26.6f, yCentro, -11f), new Vector3(1f, alto, 46f));
        CrearBarreraInvisible(raiz.transform, "Cielo", new Vector3(0f, yCentro + alto * 0.5f + 0.5f, -11f), new Vector3(54f, 1f, 46f));
        // Suelo exterior (su cara superior queda en y = -0.02), fuera del horneado del NavMesh.
        CrearBarreraInvisible(raiz.transform, "SueloExterior", new Vector3(0f, -0.52f, -11f), new Vector3(54f, 1f, 46f));
    }

    static void CrearBarreraInvisible(Transform padre, string nombre, Vector3 centro, Vector3 tamano)
    {
        GameObject obj = new GameObject($"Barrera_{nombre}");
        obj.transform.SetParent(padre, false);
        obj.transform.position = centro;
        BoxCollider caja = obj.AddComponent<BoxCollider>();
        caja.size = tamano;
    }

    static void HornearNavMesh(int capaEscenario)
    {
        GameObject raizNavMesh = new GameObject("NavMesh_FICCT");
        raizNavMesh.transform.SetSiblingIndex(0);

        SuperficieNavMeshTemprana superficie = raizNavMesh.AddComponent<SuperficieNavMeshTemprana>();
        superficie.collectObjects = CollectObjects.All;
        superficie.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        superficie.layerMask = 1 << capaEscenario;
        superficie.overrideVoxelSize = true;
        superficie.voxelSize = 0.12f;
        Physics.SyncTransforms();
        superficie.BuildNavMesh();

        if (superficie.navMeshData != null)
        {
            AsegurarCarpeta("Assets/Scenes");
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(RutaNavMesh) != null)
            {
                AssetDatabase.DeleteAsset(RutaNavMesh);
            }
            AssetDatabase.CreateAsset(superficie.navMeshData, RutaNavMesh);
            EditorUtility.SetDirty(superficie);
        }
    }

    static Transform CrearZonaSeguraYPatio(Transform padreEdificio, Transform padreInteractuables, int capaInteractuable, PaletaMateriales mat)
    {
        // Marca visual verde en el suelo del patio (sin collider para no afectar pasos).
        GameObject marca = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marca.name = "MarcaPuntoEncuentro";
        marca.transform.SetParent(padreEdificio, false);
        marca.transform.position = new Vector3(0f, 0.015f, -22f);
        marca.transform.localScale = new Vector3(14f, 0.03f, 10f);
        Object.DestroyImmediate(marca.GetComponent<Collider>());
        marca.GetComponent<Renderer>().sharedMaterial = mat.puntoEncuentro;

        // Trigger ZonaSegura que cubre el patio de encuentro.
        GameObject zonaObj = new GameObject("ZonaSegura_Patio");
        zonaObj.transform.position = new Vector3(0f, 1.5f, -22f);
        BoxCollider caja = zonaObj.AddComponent<BoxCollider>();
        caja.isTrigger = true;
        caja.size = new Vector3(38f, 4f, 15f);
        zonaObj.AddComponent<ZonaSegura>();

        // Punto exacto de destino para los agentes en el patio.
        GameObject punto = new GameObject("PuntoEncuentro");
        punto.transform.position = new Vector3(0f, 0f, -22f);

        // Tótem interactuable para finalizar manualmente si el jugador desea terminar antes.
        GameObject totem = new GameObject("TotemPuntoEncuentro");
        totem.transform.SetParent(padreInteractuables, false);
        totem.transform.position = new Vector3(0f, 0f, -17.5f);
        totem.layer = capaInteractuable;

        GameObject poste = CrearCaja("Poste", new Vector3(0f, 1.0f, 0f), new Vector3(0.25f, 2.0f, 0.25f), totem.transform, capaInteractuable, mat.baranda);
        poste.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        GameObject cartel = CrearCaja("Cartel", new Vector3(0f, 2.1f, 0f), new Vector3(1.6f, 0.7f, 0.12f), totem.transform, capaInteractuable, mat.puntoEncuentro);
        cartel.transform.localPosition = new Vector3(0f, 2.1f, 0f);

        totem.AddComponent<PuntoEncuentroInteractuable>();
        return punto.transform;
    }

    // -------------------------------------------------------------------------
    // ILUMINACIÓN (LUCES NORMALES + LUCES DE EMERGENCIA)
    // -------------------------------------------------------------------------

    static Light CrearSol()
    {
        GameObject obj = new GameObject("Sol");
        obj.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        Light luz = obj.AddComponent<Light>();
        luz.type = LightType.Directional;
        luz.color = new Color(1f, 0.96f, 0.9f);
        luz.intensity = 1.15f;
        luz.shadows = LightShadows.Soft;
        return luz;
    }

    static void ConstruirIluminacion(Transform padre, PaletaMateriales mat,
        List<Light> normales, List<Renderer> lamparas, List<Light> emergencia)
    {
        float[] xPasillo = { -8f, 0f, 8f };

        for (int piso = 0; piso < Pisos; piso++)
        {
            float yTecho = piso * AlturaPiso + AlturaPared - 0.1f;

            // Luces normales blancas en pasillo y aulas principales.
            for (int i = 0; i < xPasillo.Length; i++)
            {
                CrearLamparaNormal(padre, $"LuzNormal_P{piso + 1}_{i + 1}",
                    new Vector3(xPasillo[i], yTecho, 0f), mat.lamparaEncendida, normales, lamparas);
            }
            // Una luz normal en cada ala por piso para buena visibilidad inicial.
            CrearLamparaNormal(padre, $"LuzNormal_P{piso + 1}_Lab",
                new Vector3(piso == 0 ? 0f : 8f, yTecho, piso == 0 ? 6f : -6f), mat.lamparaEncendida, normales, lamparas);
            CrearLamparaNormal(padre, $"LuzNormal_P{piso + 1}_AulaOeste",
                new Vector3(-8f, yTecho, -6f), mat.lamparaEncendida, normales, lamparas);

            // Luces de emergencia rojas/ámbar en pasillo y ambas escaleras.
            CrearLuzEmergencia(padre, $"LuzEmergencia_P{piso + 1}_Centro", new Vector3(0f, yTecho - 0.15f, 0f), emergencia);
            CrearLuzEmergencia(padre, $"LuzEmergencia_P{piso + 1}_EscOeste", new Vector3(-13.5f, yTecho - 0.15f, 0f), emergencia);
            CrearLuzEmergencia(padre, $"LuzEmergencia_P{piso + 1}_EscEste", new Vector3(13.5f, yTecho - 0.15f, 0f), emergencia);
        }
    }

    static void CrearLamparaNormal(Transform padre, string nombre, Vector3 pos, Material matEncendida,
        List<Light> luces, List<Renderer> lamparas)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;

        Light luz = obj.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = new Color(1f, 0.97f, 0.92f);
        luz.intensity = 3.2f;
        luz.range = 11f;
        luz.shadows = LightShadows.None;
        luces.Add(luz);

        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "Panel";
        panel.transform.SetParent(obj.transform, false);
        panel.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        panel.transform.localScale = new Vector3(1.2f, 0.06f, 0.35f);
        Object.DestroyImmediate(panel.GetComponent<Collider>());
        Renderer r = panel.GetComponent<Renderer>();
        r.sharedMaterial = matEncendida;
        lamparas.Add(r);
    }

    static void CrearLuzEmergencia(Transform padre, string nombre, Vector3 pos, List<Light> emergencia)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;

        Light luz = obj.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = new Color(1f, 0.22f, 0.12f);
        luz.intensity = 3.5f;
        luz.range = 13f;
        luz.shadows = LightShadows.None;
        emergencia.Add(luz);
    }

    // -------------------------------------------------------------------------
    // SEÑALES DE SALIDA (SHADER GRAPH)
    // -------------------------------------------------------------------------

    static void ConstruirSenales(Transform padre, PaletaMateriales mat, List<SenalSalida> senalesSalidaPrincipal)
    {
        // Señales sobre la Salida Principal (se pondrán rojas parpadeantes al bloquearse la ruta).
        senalesSalidaPrincipal.Add(CrearSenal(padre, "Senal_SalidaPrincipal_Int", new Vector3(0f, 2.85f, -9.75f), Quaternion.identity, mat));
        senalesSalidaPrincipal.Add(CrearSenal(padre, "Senal_SalidaPrincipal_Ext", new Vector3(0f, 2.85f, -10.25f), Quaternion.Euler(0f, 180f, 0f), mat));

        // Señales sobre la Salida de Emergencia (Este - siempre libre).
        CrearSenal(padre, "Senal_SalidaEmergencia_Int", new Vector3(15f, 2.85f, -9.75f), Quaternion.identity, mat);
        CrearSenal(padre, "Senal_SalidaEmergencia_Ext", new Vector3(15f, 2.85f, -10.25f), Quaternion.Euler(0f, 180f, 0f), mat);

        // Señales en las entradas de ambas escaleras en los 4 pisos.
        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AlturaPiso + 2.85f;
            CrearSenal(padre, $"Senal_EscOeste_P{piso + 1}", new Vector3(-11.7f, y, 0f), Quaternion.Euler(0f, 90f, 0f), mat);
            CrearSenal(padre, $"Senal_EscEste_P{piso + 1}", new Vector3(11.7f, y, 0f), Quaternion.Euler(0f, -90f, 0f), mat);
        }
    }

    static SenalSalida CrearSenal(Transform padre, string nombre, Vector3 pos, Quaternion rot, PaletaMateriales mat)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        obj.transform.rotation = rot;

        GameObject carcasa = GameObject.CreatePrimitive(PrimitiveType.Cube);
        carcasa.name = "Carcasa";
        carcasa.transform.SetParent(obj.transform, false);
        carcasa.transform.localScale = new Vector3(1.3f, 0.42f, 0.1f);
        Object.DestroyImmediate(carcasa.GetComponent<Collider>());
        carcasa.GetComponent<Renderer>().sharedMaterial = mat.baranda;

        GameObject pantalla = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pantalla.name = "PantallaShaderGraph";
        pantalla.transform.SetParent(obj.transform, false);
        pantalla.transform.localPosition = new Vector3(0f, 0f, 0.01f);
        pantalla.transform.localScale = new Vector3(1.18f, 0.32f, 0.11f);
        Object.DestroyImmediate(pantalla.GetComponent<Collider>());
        Renderer r = pantalla.GetComponent<Renderer>();
        r.sharedMaterial = mat.senalSalida;

        SenalSalida senal = obj.AddComponent<SenalSalida>();
        AsignarObjeto(senal, "pantalla", r);
        return senal;
    }

    // -------------------------------------------------------------------------
    // MISIONES E INTERACTUABLES: PULSADORES, PUERTAS CORTAFUEGO, EXTINTORES
    // -------------------------------------------------------------------------

    static void ConstruirPulsadores(Transform padre, int capa, PaletaMateriales mat)
    {
        // Un pulsador en cada piso (el de Piso 2 está justo frente al punto de inicio del jugador).
        Vector3[] posiciones =
        {
            new Vector3(2.2f, 1.35f, 1.85f),
            new Vector3(1.5f, AlturaPiso + 1.35f, -1.85f),
            new Vector3(1.5f, AlturaPiso * 2f + 1.35f, -1.85f),
            new Vector3(1.5f, AlturaPiso * 3f + 1.35f, -1.85f)
        };

        for (int i = 0; i < posiciones.Length; i++)
        {
            GameObject obj = new GameObject($"PulsadorAlarma_P{i + 1}");
            obj.transform.SetParent(padre, false);
            obj.transform.position = posiciones[i];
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
            boton.transform.localPosition = new Vector3(0f, 0f, i == 0 ? -0.06f : 0.06f);
            boton.transform.localScale = new Vector3(0.22f, 0.24f, 0.1f);
            boton.layer = capa;
            Renderer rBoton = boton.GetComponent<Renderer>();
            rBoton.sharedMaterial = mat.pulsador;

            PulsadorAlarma pulsador = obj.AddComponent<PulsadorAlarma>();
            AsignarObjeto(pulsador, "botonVisual", rBoton);
        }
    }

    static void ConstruirPuertasCortafuego(Transform padre, int capa, PaletaMateriales mat)
    {
        // Puerta cortafuego en Laboratorio de Redes (Piso 2, X = 8, Z = -2) y Laboratorio de Sistemas (Piso 1, X = 0, Z = +2).
        CrearPuertaCortafuego(padre, "PuertaCortafuego_LabPiso2", new Vector3(7.0f, AlturaPiso, -2.0f), 90f, capa, mat);
        CrearPuertaCortafuego(padre, "PuertaCortafuego_LabPiso1", new Vector3(-1.0f, 0f, 2.0f), -90f, capa, mat);
    }

    // Cartel "PUERTA CORTAFUEGO" visible por ambos lados y baliza roja luminosa para reconocerla desde lejos.
    static void CrearCartelPuertaCortafuego(Transform raiz, PaletaMateriales mat)
    {
        GameObject baliza = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        baliza.name = "BalizaPuertaCortafuego";
        baliza.transform.SetParent(raiz, false);
        baliza.transform.localPosition = new Vector3(1.0f, 2.95f, 0f);
        baliza.transform.localScale = Vector3.one * 0.28f;
        Object.DestroyImmediate(baliza.GetComponent<Collider>());
        baliza.GetComponent<Renderer>().sharedMaterial = mat.pulsador;

        GameObject luz = new GameObject("LuzBaliza");
        luz.transform.SetParent(raiz, false);
        luz.transform.localPosition = new Vector3(1.0f, 2.8f, 0f);
        Light l = luz.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.15f, 0.1f);
        l.range = 7f;
        l.intensity = 2.2f;
        l.shadows = LightShadows.None;

        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        for (int lado = -1; lado <= 1; lado += 2)
        {
            GameObject texto = new GameObject(lado < 0 ? "CartelDelante" : "CartelDetras");
            texto.transform.SetParent(raiz, false);
            texto.transform.localPosition = new Vector3(1.0f, 2.62f, 0.09f * lado);
            texto.transform.localRotation = Quaternion.Euler(0f, lado < 0 ? 0f : 180f, 0f);
            TextMesh tm = texto.AddComponent<TextMesh>();
            tm.text = "PUERTA\nCORTAFUEGO";
            tm.font = fuente;
            tm.fontSize = 60;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.9f, 0.2f);
            texto.GetComponent<MeshRenderer>().sharedMaterial = fuente.material;
        }
    }

    static void CrearPuertaCortafuego(Transform padre, string nombre, Vector3 posBisagra, float anguloAbierta, int capa, PaletaMateriales mat)
    {
        GameObject raiz = new GameObject(nombre);
        raiz.transform.SetParent(padre, false);
        raiz.transform.position = posBisagra;
        raiz.layer = capa;

        GameObject pivote = new GameObject("PivoteHoja");
        pivote.transform.SetParent(raiz.transform, false);
        pivote.transform.localPosition = Vector3.zero;
        pivote.layer = capa;

        GameObject hoja = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hoja.name = "HojaPuerta";
        hoja.transform.SetParent(pivote.transform, false);
        hoja.transform.localPosition = new Vector3(1.0f, 1.25f, 0f);
        hoja.transform.localScale = new Vector3(1.96f, 2.48f, 0.12f);
        hoja.layer = capa;
        hoja.GetComponent<Renderer>().sharedMaterial = mat.puerta;

        GameObject manija = GameObject.CreatePrimitive(PrimitiveType.Cube);
        manija.name = "Manija";
        manija.transform.SetParent(pivote.transform, false);
        manija.transform.localPosition = new Vector3(1.72f, 1.05f, 0f);
        manija.transform.localScale = new Vector3(0.22f, 0.08f, 0.24f);
        manija.layer = capa;
        manija.GetComponent<Renderer>().sharedMaterial = mat.baranda;

        NavMeshObstacle obstaculo = raiz.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = new Vector3(1.0f, 1.25f, 0f);
        obstaculo.size = new Vector3(2.0f, 2.5f, 0.3f);
        obstaculo.carving = true;
        obstaculo.carveOnlyStationary = false;
        obstaculo.enabled = false;

        CrearCartelPuertaCortafuego(raiz.transform, mat);

        PuertaCortafuego puerta = raiz.AddComponent<PuertaCortafuego>();
        AsignarObjeto(puerta, "pivoteHoja", pivote.transform);
        AsignarObjeto(puerta, "obstaculoNavMesh", obstaculo);
        AsignarFloat(puerta, "anguloAbierta", anguloAbierta);
        AsignarBool(puerta, "abierta", true);
    }

    static void ConstruirPuertasAulas(Transform padre, PaletaMateriales mat)
    {
        const float anchoVano = 2.0f;
        const float altoVano = 2.5f;
        float[] centrosBays = { -8f, 0f, 8f };

        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AlturaPiso;
            for (int b = 0; b < centrosBays.Length; b++)
            {
                float cx = centrosBays[b];

                // Ala Sur (Z = -2): omite el Hall abierto de Piso 1 y la PuertaCortafuego del Lab de Redes (Piso 2).
                bool esHallSurP1 = piso == 0 && b == 1;
                bool esCortafuegoLabP2 = piso == 1 && b == 2;
                if (!esHallSurP1 && !esCortafuegoLabP2)
                {
                    CrearPuertaAula(padre, $"PuertaAula_P{piso + 1}_Sur_{b + 1}",
                        new Vector3(cx - anchoVano * 0.5f, y, -2.0f), anchoVano, altoVano, 90f, mat);
                }

                // Ala Norte (Z = +2): omite la PuertaCortafuego del Lab de Sistemas (Piso 1).
                bool esCortafuegoLabP1 = piso == 0 && b == 1;
                if (!esCortafuegoLabP1)
                {
                    CrearPuertaAula(padre, $"PuertaAula_P{piso + 1}_Norte_{b + 1}",
                        new Vector3(cx - anchoVano * 0.5f, y, 2.0f), anchoVano, altoVano, -90f, mat);
                }
            }
        }
    }

    static void CrearPuertaAula(Transform padre, string nombre, Vector3 posBisagra,
        float anchoVano, float altoVano, float anguloAbierta, PaletaMateriales mat)
    {
        GameObject raiz = new GameObject(nombre);
        raiz.transform.SetParent(padre, false);
        raiz.transform.position = posBisagra;
        raiz.layer = 0; // Fuera de capaEscenario para no afectar el NavMesh.

        // Sensor de proximidad (~1.6 m a cada lado del vano).
        BoxCollider sensor = raiz.AddComponent<BoxCollider>();
        sensor.isTrigger = true;
        sensor.center = new Vector3(anchoVano * 0.5f, altoVano * 0.5f, 0f);
        sensor.size = new Vector3(anchoVano + 0.8f, altoVano, 3.2f);

        GameObject pivote = new GameObject("PivoteHoja");
        pivote.transform.SetParent(raiz.transform, false);
        pivote.transform.localPosition = Vector3.zero;
        pivote.layer = 0;

        GameObject hoja = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hoja.name = "HojaPuerta";
        hoja.transform.SetParent(pivote.transform, false);
        hoja.transform.localPosition = new Vector3(anchoVano * 0.5f, altoVano * 0.5f, 0f);
        hoja.transform.localScale = new Vector3(anchoVano, altoVano - 0.02f, 0.08f);
        hoja.layer = 0;
        hoja.GetComponent<Renderer>().sharedMaterial = mat.puertaMadera;
        Collider colHoja = hoja.GetComponent<Collider>();

        GameObject manija = GameObject.CreatePrimitive(PrimitiveType.Cube);
        manija.name = "Manija";
        manija.transform.SetParent(pivote.transform, false);
        manija.transform.localPosition = new Vector3(anchoVano - 0.24f, 1.02f, 0f);
        manija.transform.localScale = new Vector3(0.18f, 0.06f, 0.18f);
        manija.layer = 0;
        Object.DestroyImmediate(manija.GetComponent<Collider>());
        manija.GetComponent<Renderer>().sharedMaterial = mat.baranda;

        PuertaAula puerta = raiz.AddComponent<PuertaAula>();
        AsignarObjeto(puerta, "pivoteHoja", pivote.transform);
        AsignarObjeto(puerta, "colisionadorHoja", colHoja);
        AsignarFloat(puerta, "anguloAbierta", anguloAbierta);
        AsignarFloat(puerta, "anguloCerrada", 0f);
        AsignarFloat(puerta, "retardoCierre", 2f);
    }

    static void ConstruirExtintores(Transform padre, int capa, PaletaMateriales mat)
    {
        // Extintores en pasillos de todos los pisos (el de Piso 2 cerca del jugador).
        Vector3[] posiciones =
        {
            new Vector3(-3.2f, 0f, 1.55f),
            new Vector3(1.5f, AlturaPiso, 1.55f),
            new Vector3(-3.2f, AlturaPiso * 2f, 1.55f),
            new Vector3(3.2f, AlturaPiso * 3f, 1.55f)
        };

        for (int i = 0; i < posiciones.Length; i++)
        {
            GameObject ext = new GameObject($"Extintor_P{i + 1}");
            ext.transform.SetParent(padre, false);
            ext.transform.position = posiciones[i];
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

    // -------------------------------------------------------------------------
    // FUEGOS, PROPAGACIÓN Y RUTA BLOQUEADA
    // -------------------------------------------------------------------------

    static void ConstruirFuegos(Transform padre, List<Fuego> focosPropagacion)
    {
        GameObject prefabFuego = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabFuego);

        // Focos que encienden al iniciar el incendio (crecimiento moderado para ~3 min de evacuación):
        // 1. Fuego GRANDE en Laboratorio de Redes (Piso 2) - no se apaga con extintor.
        CrearFocoFuego(prefabFuego, padre, "Fuego_Grande_LabPiso2", new Vector3(9.6f, AlturaPiso, -6.2f),
            encenderConIncendio: true, esGrande: true, escalaInicial: 1.75f, escalaMaxima: 2.1f, crecimiento: 0.015f);

        // 2. Fuego PEQUEÑO en pasillo Piso 2 - apagable con extintor (crece lento).
        CrearFocoFuego(prefabFuego, padre, "Fuego_Pequeno_PasilloP2", new Vector3(4.2f, AlturaPiso, -0.5f),
            encenderConIncendio: true, esGrande: false, escalaInicial: 0.75f, escalaMaxima: 1.6f, crecimiento: 0.012f);

        // 3. Fuego PEQUEÑO en pasillo Piso 1 - apagable con extintor.
        CrearFocoFuego(prefabFuego, padre, "Fuego_Pequeno_PasilloP1", new Vector3(-5.2f, 0f, 0.6f),
            encenderConIncendio: true, esGrande: false, escalaInicial: 0.75f, escalaMaxima: 1.6f, crecimiento: 0.012f);

        // Focos secundarios que enciende PropagacionFuego con corrutinas durante el simulacro
        // (nunca bloquean la Escalera ni la Salida de Emergencia Este).
        focosPropagacion.Add(CrearFocoFuego(prefabFuego, padre, "Fuego_Prop_Aula204", new Vector3(0f, AlturaPiso, 5.5f),
            encenderConIncendio: false, esGrande: false, escalaInicial: 0.8f, escalaMaxima: 1.7f, crecimiento: 0.015f));

        focosPropagacion.Add(CrearFocoFuego(prefabFuego, padre, "Fuego_Prop_PasilloP3", new Vector3(4.5f, AlturaPiso * 2f, 0.5f),
            encenderConIncendio: false, esGrande: false, escalaInicial: 0.8f, escalaMaxima: 1.7f, crecimiento: 0.015f));

        focosPropagacion.Add(CrearFocoFuego(prefabFuego, padre, "Fuego_Prop_LabP1", new Vector3(0.5f, 0f, 6.5f),
            encenderConIncendio: false, esGrande: true, escalaInicial: 1.6f, escalaMaxima: 2.0f, crecimiento: 0.015f));

        focosPropagacion.Add(CrearFocoFuego(prefabFuego, padre, "Fuego_Prop_PasilloP4", new Vector3(3.5f, AlturaPiso * 3f, 0.5f),
            encenderConIncendio: false, esGrande: false, escalaInicial: 0.8f, escalaMaxima: 1.7f, crecimiento: 0.015f));
    }

    static Fuego CrearFocoFuego(GameObject prefab, Transform padre, string nombre, Vector3 pos,
        bool encenderConIncendio, bool esGrande, float escalaInicial, float escalaMaxima, float crecimiento)
    {
        GameObject obj = prefab != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, padre)
            : new GameObject(nombre);

        obj.name = nombre;
        obj.transform.position = pos;

        Fuego fuego = obj.GetComponent<Fuego>();
        if (fuego == null)
        {
            fuego = obj.AddComponent<Fuego>();
        }

        AsignarBool(fuego, "encenderConIncendio", encenderConIncendio);
        AsignarBool(fuego, "esGrande", esGrande);
        AsignarFloat(fuego, "escalaInicial", escalaInicial);
        AsignarFloat(fuego, "escalaMaxima", escalaMaxima);
        AsignarFloat(fuego, "crecimientoPorSegundo", crecimiento);
        AsignarFloat(fuego, "escalaGrande", 1.5f);
        AsignarFloat(fuego, "segundosParaApagar", 2.6f);
        AsignarFloat(fuego, "escalaApagado", 0.3f);
        MejorarFuego(obj, esGrande);

        // El obstáculo del fuego se enciende solo cuando arde (Fuego.cs); apagado en la escena para no tallar el NavMesh antes de tiempo.
        NavMeshObstacle obstaculoFuego = obj.GetComponent<NavMeshObstacle>();
        if (obstaculoFuego != null) obstaculoFuego.enabled = false;

        return fuego;
    }

    static void ConstruirHumoEdificio(Transform padre, Material matHumo,
        List<ParticleSystem> emisores, List<int> pisosEmisores)
    {
        // Presupuesto máximo de humo en edificio: 4 pisos x (2x95 pasillo + 2x75 escaleras) = 1360 partículas máx.
        // Sumado a los 8 focos de fuego (~570 máx), queda siempre muy por debajo de 2500 partículas vivas.
        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AlturaPiso;

            emisores.Add(CrearEmisorHumoZona(padre, $"Humo_P{piso + 1}_PasilloOeste",
                new Vector3(-6f, y + 2.35f, 0f), new Vector3(11f, 0.9f, 3.2f), matHumo, 95));
            pisosEmisores.Add(piso);

            emisores.Add(CrearEmisorHumoZona(padre, $"Humo_P{piso + 1}_PasilloEste",
                new Vector3(6f, y + 2.35f, 0f), new Vector3(11f, 0.9f, 3.2f), matHumo, 95));
            pisosEmisores.Add(piso);

            emisores.Add(CrearEmisorHumoZona(padre, $"Humo_P{piso + 1}_EscOeste",
                new Vector3(-15f, y + 2.3f, 0f), new Vector3(4.8f, 1.2f, 14f), matHumo, 75));
            pisosEmisores.Add(piso);

            emisores.Add(CrearEmisorHumoZona(padre, $"Humo_P{piso + 1}_EscEste",
                new Vector3(15f, y + 2.3f, 0f), new Vector3(4.8f, 1.2f, 14f), matHumo, 75));
            pisosEmisores.Add(piso);
        }
    }

    static ParticleSystem CrearEmisorHumoZona(Transform padre, string nombre, Vector3 pos,
        Vector3 tamanoCaja, Material matHumo, int maxParticulas)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        obj.layer = 0;

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 10f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.32f, 0.32f, 0.34f, 0.25f),
            new Color(0.18f, 0.18f, 0.20f, 0.25f));
        main.maxParticles = maxParticulas;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.Automatic;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = tamanoCaja;

        ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.04f, 0.08f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

        ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

        ParticleSystem.SizeOverLifetimeModule tam = ps.sizeOverLifetime;
        tam.enabled = true;
        tam.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.35f));

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.88f, 0.88f, 0.9f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.85f, 0.72f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        ParticleSystem.CollisionModule colision = ps.collision;
        colision.enabled = false;
        ParticleSystem.LightsModule luces = ps.lights;
        luces.enabled = false;
        ParticleSystem.NoiseModule ruido = ps.noise;
        ruido.enabled = false;

        ParticleSystemRenderer r = obj.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = matHumo;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 0.85f;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        return ps;
    }

    static void ConstruirRutaBloqueada(Transform padre, Transform padreFuegos, PaletaMateriales mat, List<SenalSalida> senalesSalidaPrincipal)
    {
        // Bloquea la Salida Principal (X = 0, Z = -10) tras sonar la alarma.
        // La Salida de Emergencia Este (X = +15, Z = -10) permanece siempre abierta.
        GameObject bloqueo = new GameObject("RutaBloqueada_SalidaPrincipal");
        bloqueo.transform.SetParent(padre, false);
        bloqueo.transform.position = new Vector3(0f, 0f, -10f);

        GameObject visual = new GameObject("DerrumbeVisual");
        visual.transform.SetParent(bloqueo.transform, false);

        GameObject viga = CrearCaja("VigaCaida", new Vector3(0f, 0.65f, -9.9f), new Vector3(3.4f, 1.3f, 0.9f), visual.transform, 0, mat.escombro);
        viga.isStatic = false;
        viga.transform.rotation = Quaternion.Euler(4f, 6f, -8f);
        GameObject escIzq = CrearCaja("EscombroIzq", new Vector3(-0.9f, 0.55f, -9.5f), new Vector3(1.2f, 1.1f, 1.1f), visual.transform, 0, mat.escombro);
        escIzq.isStatic = false;
        escIzq.transform.rotation = Quaternion.Euler(0f, 22f, 10f);
        GameObject escDer = CrearCaja("EscombroDer", new Vector3(0.95f, 0.7f, -10.3f), new Vector3(1.3f, 1.4f, 1.0f), visual.transform, 0, mat.escombro);
        escDer.isStatic = false;
        escDer.transform.rotation = Quaternion.Euler(-6f, -18f, -12f);

        NavMeshObstacle obstaculo = bloqueo.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = new Vector3(0f, 1.3f, 0f);
        obstaculo.size = new Vector3(3.8f, 2.8f, 1.8f);
        obstaculo.carving = true;
        obstaculo.carveOnlyStationary = false;

        GameObject prefabFuego = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabFuego);
        Fuego fuegoBloqueo = CrearFocoFuego(prefabFuego, padreFuegos, "Fuego_DerrumbeSalidaPrincipal",
            new Vector3(0f, 0f, -9.4f), encenderConIncendio: false, esGrande: true,
            escalaInicial: 1.65f, escalaMaxima: 1.9f, crecimiento: 0.015f);

        RutaBloqueada ruta = bloqueo.AddComponent<RutaBloqueada>();
        AsignarFloat(ruta, "segundosTrasAlarma", 10f);
        AsignarObjeto(ruta, "visualDerrumbe", visual);
        AsignarObjeto(ruta, "obstaculoNavMesh", obstaculo);
        AsignarObjeto(ruta, "fuegoBloqueo", fuegoBloqueo);
        AsignarArrayObjetos(ruta, "senalesAfectadas", senalesSalidaPrincipal);
    }

    // -------------------------------------------------------------------------
    // PERSONAS (24 EN TOTAL: 20 NORMALES + 1 DESORIENTADA + 3 ATRAPADAS/HERIDAS)
    // -------------------------------------------------------------------------

    static void ConstruirPersonas(Transform padre, Transform padrePuntos, Transform puntoEncuentro, PaletaMateriales mat)
    {
        GeneradorPersonasFICCT.PaletaPersonas paletaPersonas = GeneradorPersonasFICCT.PrepararPrefabsYMateriales(
            mat.chalecoAyuda, out GameObject prefabHombre, out GameObject prefabMujer);
        GameObject prefabRespaldo = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabPersona);
        System.Random rngSkins = new System.Random(GeneradorPersonasFICCT.SemillaFija);

        // Puntos intermedios para variar las rutas de evacuación (escalera Oeste vs escalera Este y salidas).
        Transform rutaOesteP1 = CrearPunto(padrePuntos, "Ruta_Oeste_P1", new Vector3(-13.5f, 0f, 0f));
        Transform rutaEsteP1 = CrearPunto(padrePuntos, "Ruta_Este_P1", new Vector3(13.5f, 0f, -4f));
        Transform rutaSalidaEmergencia = CrearPunto(padrePuntos, "Ruta_SalidaEmergencia", new Vector3(15f, 0f, -11.5f));
        Transform rutaSalidaPrincipal = CrearPunto(padrePuntos, "Ruta_SalidaPrincipal", new Vector3(0f, 0f, -11.5f));

        Transform[] intermedios = { rutaOesteP1, rutaEsteP1, rutaSalidaEmergencia, rutaSalidaPrincipal, null };

        // 20 personas normales repartidas en aulas y pasillos de los 4 pisos (5 por piso), alternando hombre/mujer.
        int contador = 0;
        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AlturaPiso;
            Vector3[] spawns =
            {
                new Vector3(-8f, y, -5.5f),
                new Vector3(0f, y, 3.8f),
                new Vector3(8f, y, 5.5f),
                new Vector3(-7f, y, 5.5f),
                new Vector3(piso == 1 ? -1f : 7.5f, y, -5.5f)
            };

            for (int i = 0; i < spawns.Length; i++)
            {
                contador++;
                Vector3 pos = spawns[i];
                bool esMujer = (contador % 2) == 0;
                GameObject prefabElegido = (esMujer ? prefabMujer : prefabHombre) ?? prefabRespaldo;
                GameObject personaObj = InstanciarPersona(prefabElegido, padre, $"Persona_{contador:00}_P{piso + 1}", pos);
                GeneradorPersonasFICCT.AplicarVariacion(personaObj, rngSkins, paletaPersonas);

                // Velocidad y retraso variados.
                NavMeshAgent agente = personaObj.GetComponent<NavMeshAgent>();
                if (agente != null)
                {
                    agente.speed = 3.0f + ((contador * 37) % 16) * 0.1f; // 3.0 a 4.5 m/s
                    agente.avoidancePriority = 35 + (contador % 30);
                }

                PersonaEvacuando ev = personaObj.GetComponent<PersonaEvacuando>();
                AsignarObjeto(ev, "puntoEncuentro", puntoEncuentro);
                AsignarObjeto(ev, "puntoIntermedio", intermedios[contador % intermedios.Length]);
                AsignarBool(ev, "necesitaAyuda", false);
                AsignarFloat(ev, "retrasoReaccion", 0.35f + (contador % 6) * 0.38f);

                // Puntos de actividad previos a la alarma (aula <-> pasillo <-> otra aula).
                Transform wp1 = CrearPunto(padrePuntos, $"WP_{contador}_A", pos);
                Transform wp2 = CrearPunto(padrePuntos, $"WP_{contador}_B", new Vector3(Mathf.Clamp(pos.x, -9f, 9f), y, 0f));
                Transform wp3 = CrearPunto(padrePuntos, $"WP_{contador}_C", new Vector3(Mathf.Clamp(-pos.x * 0.5f, -9f, 9f), y, 0f));

                ActividadPersona act = personaObj.AddComponent<ActividadPersona>();
                AsignarArrayObjetos(act, "puntosActividad", new[] { wp1, wp2, wp3 });
                AsignarFloat(act, "velocidadNormal", 1.35f + (contador % 4) * 0.15f);
            }
        }

        // 4 personas que necesitan ayuda (1 desorientada + 3 atrapadas/heridas), alternando mujer/hombre.
        CrearPersonaNecesitada(prefabMujer ?? prefabRespaldo, padre, puntoEncuentro, "Persona_Desorientada_P1",
            new Vector3(-9.5f, 0f, -0.5f), "persona desorientada", mat, rngSkins, paletaPersonas);

        CrearPersonaNecesitada(prefabHombre ?? prefabRespaldo, padre, puntoEncuentro, "Persona_Atrapada_P2",
            new Vector3(-8.2f, AlturaPiso, -6.0f), "estudiante atrapado (Piso 2)", mat, rngSkins, paletaPersonas);

        CrearPersonaNecesitada(prefabMujer ?? prefabRespaldo, padre, puntoEncuentro, "Persona_Herida_P3",
            new Vector3(0.0f, AlturaPiso * 2f, -6.0f), "persona herida (Piso 3)", mat, rngSkins, paletaPersonas);

        CrearPersonaNecesitada(prefabHombre ?? prefabRespaldo, padre, puntoEncuentro, "Persona_Atrapada_P4",
            new Vector3(-8.0f, AlturaPiso * 3f, -5.8f), "docente atrapado (Piso 4)", mat, rngSkins, paletaPersonas);
    }

    static GameObject InstanciarPersona(GameObject prefab, Transform padre, string nombre, Vector3 pos)
    {
        GameObject obj = prefab != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, padre)
            : CrearPersonaFallback(padre);

        obj.name = nombre;
        obj.transform.position = pos;

        // Se habilita en PersonaEvacuando.Start luego de que NavMesh_FICCT registre el NavMeshData en el build.
        NavMeshAgent agente = obj.GetComponent<NavMeshAgent>();
        if (agente != null)
        {
            agente.enabled = false;
        }
        return obj;
    }

    static GameObject CrearPersonaFallback(Transform padre)
    {
        GameObject raiz = new GameObject("Persona");
        raiz.transform.SetParent(padre, false);
        NavMeshAgent agente = raiz.AddComponent<NavMeshAgent>();
        agente.radius = 0.3f;
        agente.height = 1.8f;
        agente.speed = 4f;

        CapsuleCollider col = raiz.AddComponent<CapsuleCollider>();
        col.isTrigger = false;
        col.radius = 0.3f;
        col.height = 1.8f;
        col.center = new Vector3(0f, 0.9f, 0f);

        Rigidbody rb = raiz.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        GameObject cuerpo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        cuerpo.name = "Cuerpo";
        cuerpo.transform.SetParent(raiz.transform, false);
        cuerpo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        cuerpo.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
        Object.DestroyImmediate(cuerpo.GetComponent<Collider>());

        PersonaEvacuando ev = raiz.AddComponent<PersonaEvacuando>();
        AsignarObjeto(ev, "cuerpo", cuerpo.transform);
        return raiz;
    }

    static void CrearPersonaNecesitada(GameObject prefab, Transform padre, Transform puntoEncuentro,
        string nombre, Vector3 pos, string descripcion, PaletaMateriales mat,
        System.Random rngSkins, GeneradorPersonasFICCT.PaletaPersonas paletaPersonas, int puntos = 5)
    {
        GameObject obj = InstanciarPersona(prefab, padre, nombre, pos);
        GeneradorPersonasFICCT.AplicarVariacion(obj, rngSkins, paletaPersonas);

        // Diferencia visualmente a las personas que requieren ayuda (hijo Chaleco naranja + marcador superior).
        GeneradorPersonasFICCT.ActivarChaleco(obj, mat.chalecoAyuda);

        GameObject indicador = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        indicador.name = "IndicadorAyuda";
        indicador.transform.SetParent(obj.transform, false);
        indicador.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        indicador.transform.localScale = Vector3.one * 0.28f;
        Object.DestroyImmediate(indicador.GetComponent<Collider>());
        Renderer rInd = indicador.GetComponent<Renderer>();
        rInd.sharedMaterial = mat.indicadorAyuda;

        PersonaEvacuando ev = obj.GetComponent<PersonaEvacuando>();
        AsignarObjeto(ev, "puntoEncuentro", puntoEncuentro);
        AsignarBool(ev, "necesitaAyuda", true);
        AsignarFloat(ev, "retrasoReaccion", 0.2f);
        AsignarFloat(ev, "velocidadSiguiendo", 3.6f);
        AsignarFloat(ev, "distanciaAlLider", 1.7f);

        PersonaRescatable resc = obj.AddComponent<PersonaRescatable>();
        AsignarString(resc, "rolDescripcion", descripcion);
        AsignarObjeto(resc, "indicadorVisual", rInd);
        AsignarInt(resc, "puntos", puntos);
    }

    // -------------------------------------------------------------------------
    // JUGADOR (PRIMERA PERSONA + EXTINTOR + INTERACCIÓN + HUMO + SALUD)
    // -------------------------------------------------------------------------

    static GameObject CrearJugador(int capaJugador, PaletaMateriales mat,
        out ControladorPrimeraPersona controlador, out SaludJugador salud,
        out InteraccionJugador interaccion, out ExtintorJugador extintorJugador, out DanoHumo danoHumo)
    {
        GameObject jugador = new GameObject("Jugador");
        jugador.tag = "Player";
        jugador.layer = capaJugador;
        // Inicia en Piso 2 mirando hacia el pulsador de alarma, extintor y Laboratorio de Redes.
        jugador.transform.position = new Vector3(-1.5f, AlturaPiso * 4f + 0.05f, 0f);   // siempre se empieza en el último piso
        jugador.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

        CharacterController cc = jugador.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 45f;
        cc.stepOffset = 0.35f;

        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.transform.SetParent(jugador.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        Camera cam = camObj.AddComponent<Camera>();
        cam.nearClipPlane = 0.08f;
        cam.farClipPlane = 140f;
        ConfigurarPostProceso(cam);
        camObj.AddComponent<AudioListener>();

        // Modelo de extintor en mano (oculto hasta recogerlo) + partículas de espuma.
        GameObject extMano = new GameObject("ExtintorEnMano");
        extMano.transform.SetParent(camObj.transform, false);
        extMano.transform.localPosition = new Vector3(0.3f, -0.42f, 0.62f);
        extMano.transform.localRotation = Quaternion.Euler(8f, -12f, 0f);

        GameObject cuerpoExt = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        cuerpoExt.name = "CuerpoExtintor";
        cuerpoExt.transform.SetParent(extMano.transform, false);
        cuerpoExt.transform.localScale = new Vector3(0.1f, 0.15f, 0.1f);
        Object.DestroyImmediate(cuerpoExt.GetComponent<Collider>());
        cuerpoExt.GetComponent<Renderer>().sharedMaterial = mat.extintor;
        Material negroExt = GuardarMaterial("Mat_ExtintorValvula", Shader.Find("Universal Render Pipeline/Lit"), new Color(0.06f, 0.06f, 0.07f), 0.5f);
        ParteExtintor(extMano.transform, "Etiqueta", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.102f, 0.045f, 0.102f), mat.paredExterior, Vector3.zero);
        ParteExtintor(extMano.transform, "Valvula", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.035f, 0.025f, 0.035f), negroExt, Vector3.zero);
        ParteExtintor(extMano.transform, "Manija", PrimitiveType.Cube, new Vector3(0f, 0.19f, -0.03f), new Vector3(0.025f, 0.012f, 0.11f), negroExt, new Vector3(-12f, 0f, 0f));
        ParteExtintor(extMano.transform, "Manguera", PrimitiveType.Cylinder, new Vector3(-0.035f, 0.17f, 0.08f), new Vector3(0.018f, 0.07f, 0.018f), negroExt, new Vector3(70f, 0f, 0f));
        ParteExtintor(extMano.transform, "Boquilla", PrimitiveType.Cylinder, new Vector3(-0.04f, 0.15f, 0.17f), new Vector3(0.028f, 0.03f, 0.028f), negroExt, new Vector3(90f, 0f, 0f));

        GameObject chorroObj = new GameObject("ChorroEspuma");
        chorroObj.transform.SetParent(extMano.transform, false);
        chorroObj.transform.localPosition = new Vector3(-0.04f, 0.15f, 0.2f);
        ParticleSystem psEspuma = CrearSistemaParticulas(chorroObj, mat.espuma, 9f, 0.55f, 0.22f, 90f, 12f);

        // Partículas de llamas en vista para SaludJugador.
        GameObject llamasVistaObj = new GameObject("LlamasEnVista");
        llamasVistaObj.transform.SetParent(camObj.transform, false);
        llamasVistaObj.transform.localPosition = new Vector3(0f, -0.35f, 0.45f);
        llamasVistaObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem psLlamas = CrearSistemaParticulas(llamasVistaObj, mat.particulaFuego, 1.2f, 0.45f, 0.25f, 35f, 25f);

        // Sonido de quemadura.
        AudioSource audioQuemadura = jugador.AddComponent<AudioSource>();
        audioQuemadura.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RutaAudioFuego);
        audioQuemadura.loop = true;
        audioQuemadura.playOnAwake = false;
        audioQuemadura.spatialBlend = 0f;
        audioQuemadura.volume = 0.65f;

        controlador = jugador.AddComponent<ControladorPrimeraPersona>();
        AsignarObjeto(controlador, "camara", camObj.transform);

        LimiteEscenario limite = jugador.AddComponent<LimiteEscenario>();
        AsignarObjeto(limite, "controlador", controlador);
        AsignarBounds(limite, "limites", new Bounds(new Vector3(0f, 8f, -10f), new Vector3(82f, 36f, 62f)));

        // Balance final FICCT: vida 100, fuego directo 12 HP/s durante 1.5 s al salir (~18 HP por roce).
        salud = jugador.AddComponent<SaludJugador>();
        AsignarObjeto(salud, "controlador", controlador);
        AsignarObjeto(salud, "llamasEnVista", psLlamas);
        AsignarObjeto(salud, "sonidoQuemadura", audioQuemadura);
        AsignarFloat(salud, "vidaMaxima", 100f);
        AsignarFloat(salud, "danoPorSegundo", 12f);
        AsignarFloat(salud, "segundosEnLlamas", 1.5f);

        interaccion = jugador.AddComponent<InteraccionJugador>();
        AsignarObjeto(interaccion, "camara", camObj.transform);

        extintorJugador = jugador.AddComponent<ExtintorJugador>();
        AsignarObjeto(extintorJugador, "camara", camObj.transform);
        AsignarObjeto(extintorJugador, "modeloEnMano", extMano);
        AsignarObjeto(extintorJugador, "chorroEspuma", psEspuma);

        // Balance final de humo: 60 s sin humo denso al inicio, rampa 45 s, 1.15 HP/s de pie vs 0.30 HP/s agachado (proporción ~3.83:1), puerta x0.55.
        danoHumo = jugador.AddComponent<DanoHumo>();
        AsignarObjeto(danoHumo, "salud", salud);
        AsignarObjeto(danoHumo, "controlador", controlador);
        AsignarBounds(danoHumo, "zonaInterior", new Bounds(new Vector3(0f, 8.75f, 0f), new Vector3(48f, 17.5f, 18f)));
        AsignarFloat(danoHumo, "segundosHastaHumoDenso", 60f);
        AsignarFloat(danoHumo, "segundosRampaHumo", 45f);
        AsignarFloat(danoHumo, "danoDePiePorSegundo", 1.15f);
        AsignarFloat(danoHumo, "danoAgachadoPorSegundo", 0.30f);
        AsignarFloat(danoHumo, "factorPuertaCerrada", 0.55f);

        return jugador;
    }

    static ParticleSystem CrearSistemaParticulas(GameObject obj, Material mat,
        float velocidad, float vida, float tamano, float emision, float angulo)
    {
        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startSpeed = velocidad;
        main.startLifetime = vida;
        main.startSize = tamano;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = emision;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angulo;
        shape.radius = 0.05f;

        ParticleSystemRenderer r = obj.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        return ps;
    }

    // -------------------------------------------------------------------------
    // UI: HUD + PANTALLA DE RESULTADOS + EVENTSYSTEM (INPUT SYSTEM)
    // -------------------------------------------------------------------------

    static void CrearInterfaz(SaludJugador salud, ControladorPrimeraPersona controlador,
        InteraccionJugador interaccion, ExtintorJugador extintor, DanoHumo danoHumo,
        out PantallaResultados pantallaResultados, out RawImage vinetaHumo)
    {
        // EventSystem compatible con el nuevo Input System.
        GameObject evSys = new GameObject("EventSystem");
        evSys.AddComponent<EventSystem>();
        evSys.AddComponent<InputSystemUIInputModule>();

        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fuente == null)
        {
            fuente = Font.CreateDynamicFontFromOSFont("Arial", 18);
        }

        GameObject canvasObj = new GameObject("CanvasHUD");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        Transform tc = canvasObj.transform;

        // Viñeta/oscurecimiento de humo en pantalla (controlada por GestorHumo).
        GameObject vinetaObj = new GameObject("VinetaHumo");
        vinetaObj.transform.SetParent(tc, false);
        RectTransform rtVineta = vinetaObj.AddComponent<RectTransform>();
        rtVineta.anchorMin = Vector2.zero;
        rtVineta.anchorMax = Vector2.one;
        rtVineta.offsetMin = Vector2.zero;
        rtVineta.offsetMax = Vector2.zero;
        vinetaHumo = vinetaObj.AddComponent<RawImage>();
        vinetaHumo.color = new Color(0.12f, 0.12f, 0.14f, 0f);
        vinetaHumo.raycastTarget = false;

        // Pantalla roja al quemarse (SaludJugador).
        Image pantallaRoja = CrearPanel(tc, "PantallaRoja", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 0.05f, 0.05f, 0f));
        pantallaRoja.raycastTarget = false;

        // Mira central.
        Image mira = CrearPanel(tc, "Mira", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7f, 7f), new Color(1f, 1f, 1f, 0.85f));
        mira.raycastTarget = false;

        // Barra de vida (arriba izquierda).
        Image fondoVida = CrearPanel(tc, "PanelVida", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(200f, -55f), new Vector2(360f, 76f), new Color(0f, 0f, 0f, 0.62f));
        Text txtVida = CrearTexto(fondoVida.transform, "TextoVida", "VIDA: 100%", fuente, 22, TextAnchor.MiddleLeft, Color.white,
            new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, 0f));
        Slider barraVida = CrearSliderVida(fondoVida.transform);

        AsignarObjeto(salud, "barraVida", barraVida);
        AsignarObjeto(salud, "pantallaRoja", pantallaRoja);

        // Objetivo actual (arriba centro).
        Image panelObj = CrearPanel(tc, "PanelObjetivo", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(820f, 54f), new Color(0f, 0f, 0f, 0.65f));
        Text txtObjetivo = CrearTexto(panelObj.transform, "TextoObjetivo", "OBJETIVO", fuente, 23, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.35f),
            Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

        // Aviso temporal de eventos (bajo el objetivo).
        Image panelAviso = CrearPanel(tc, "PanelAviso", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(880f, 52f), new Color(0.68f, 0.14f, 0.08f, 0.88f));
        Text txtAviso = CrearTexto(panelAviso.transform, "TextoAviso", "", fuente, 21, TextAnchor.MiddleCenter, Color.white,
            Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));

        // Lista de misiones (arriba derecha).
        Image panelMisiones = CrearPanel(tc, "PanelMisiones", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-245f, -105f), new Vector2(450f, 175f), new Color(0f, 0f, 0f, 0.65f));
        Text txtMisiones = CrearTexto(panelMisiones.transform, "TextoMisiones", "MISIONES", fuente, 18, TextAnchor.UpperLeft, Color.white,
            Vector2.zero, Vector2.one, new Vector2(14f, 10f), new Vector2(-14f, -10f));

        // Aviso de interacción con E (abajo centro).
        Image panelInt = CrearPanel(tc, "PanelInteraccion", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 145f), new Vector2(640f, 52f), new Color(0.08f, 0.18f, 0.28f, 0.85f));
        Text txtInt = CrearTexto(panelInt.transform, "TextoInteraccion", "", fuente, 22, TextAnchor.MiddleCenter, new Color(0.5f, 0.95f, 1f),
            Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
        panelInt.gameObject.SetActive(false);

        // Estado de postura, humo y extintor (abajo izquierda).
        Image panelEstado = CrearPanel(tc, "PanelEstado", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(310f, 55f), new Vector2(580f, 76f), new Color(0f, 0f, 0f, 0.62f));
        Text txtEstado = CrearTexto(panelEstado.transform, "TextoEstado", "", fuente, 18, TextAnchor.MiddleLeft, Color.white,
            Vector2.zero, Vector2.one, new Vector2(14f, 6f), new Vector2(-14f, -6f));

        // Componente HUD.
        HudSimulacro hud = canvasObj.AddComponent<HudSimulacro>();
        AsignarObjeto(hud, "saludJugador", salud);
        AsignarObjeto(hud, "controlador", controlador);
        AsignarObjeto(hud, "interaccion", interaccion);
        AsignarObjeto(hud, "extintor", extintor);
        AsignarObjeto(hud, "danoHumo", danoHumo);
        AsignarObjeto(hud, "textoVida", txtVida);
        AsignarObjeto(hud, "textoObjetivo", txtObjetivo);
        AsignarObjeto(hud, "textoMisiones", txtMisiones);
        AsignarObjeto(hud, "textoInteraccion", txtInt);
        AsignarObjeto(hud, "panelInteraccion", panelInt.gameObject);
        AsignarObjeto(hud, "textoEstado", txtEstado);
        AsignarObjeto(hud, "textoAviso", txtAviso);
        AsignarObjeto(hud, "panelAviso", panelAviso.gameObject);

        // Menú de pausa (Esc) — se coloca antes de PantallaResultados para que resultados siempre quede arriba.
        GameObject panelPausaRaiz = CrearInterfazMenuPausa(tc, fuente,
            out GameObject panelPausaPrincipal, out GameObject panelPausaOpciones,
            out Button btnContinuar, out Button btnOpciones, out Button btnReiniciarPausa, out Button btnSalir,
            out Slider sliderVolumen, out Text txtValorVolumen,
            out Slider sliderSensibilidad, out Text txtValorSensibilidad,
            out Button btnCalidadBaja, out Button btnCalidadMedia, out Button btnCalidadAlta,
            out Text txtCalidadActual, out Button btnVolverOpciones);

        // Pantalla de resultados (oculta al iniciar).
        Image fondoRes = CrearPanel(tc, "PantallaResultadosPanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.82f));
        Image tarjeta = CrearPanel(fondoRes.transform, "TarjetaResultados", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 600f), new Color(0.11f, 0.13f, 0.17f, 0.96f));

        Text txtTitulo = CrearTexto(tarjeta.transform, "Titulo", "RESULTADOS", fuente, 42, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0f, 0.82f), new Vector2(1f, 0.97f), new Vector2(20f, 0f), new Vector2(-20f, 0f));
        Text txtMotivo = CrearTexto(tarjeta.transform, "Motivo", "", fuente, 22, TextAnchor.MiddleCenter, new Color(0.88f, 0.9f, 0.94f),
            new Vector2(0f, 0.72f), new Vector2(1f, 0.83f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
        Text txtResumen = CrearTexto(tarjeta.transform, "Resumen", "", fuente, 22, TextAnchor.UpperLeft, Color.white,
            new Vector2(0f, 0.44f), new Vector2(1f, 0.70f), new Vector2(44f, 0f), new Vector2(-44f, 0f));
        Text txtMisionesRes = CrearTexto(tarjeta.transform, "Misiones", "", fuente, 20, TextAnchor.UpperLeft, new Color(0.85f, 0.95f, 0.85f),
            new Vector2(0f, 0.18f), new Vector2(1f, 0.44f), new Vector2(44f, 0f), new Vector2(-44f, 0f));

        Button btnReiniciar = CrearBoton(tarjeta.transform, "BotonReiniciar", "REINICIAR SIMULACRO [R]", fuente,
            new Vector2(0.5f, 0.09f), new Vector2(360f, 58f));

        fondoRes.gameObject.SetActive(false);

        pantallaResultados = canvasObj.AddComponent<PantallaResultados>();
        AsignarObjeto(pantallaResultados, "panelRaiz", fondoRes.gameObject);
        AsignarObjeto(pantallaResultados, "textoTitulo", txtTitulo);
        AsignarObjeto(pantallaResultados, "textoMotivo", txtMotivo);
        AsignarObjeto(pantallaResultados, "textoResumen", txtResumen);
        AsignarObjeto(pantallaResultados, "textoMisiones", txtMisionesRes);
        AsignarObjeto(pantallaResultados, "botonReiniciar", btnReiniciar);

        MenuPausa menuPausa = canvasObj.AddComponent<MenuPausa>();
        AsignarObjeto(menuPausa, "controlador", controlador);
        AsignarObjeto(menuPausa, "interaccion", interaccion);
        AsignarObjeto(menuPausa, "extintor", extintor);
        AsignarObjeto(menuPausa, "pantallaResultados", pantallaResultados);
        AsignarObjeto(menuPausa, "panelRaiz", panelPausaRaiz);
        AsignarObjeto(menuPausa, "panelPrincipal", panelPausaPrincipal);
        AsignarObjeto(menuPausa, "panelOpciones", panelPausaOpciones);
        AsignarObjeto(menuPausa, "botonContinuar", btnContinuar);
        AsignarObjeto(menuPausa, "botonOpciones", btnOpciones);
        AsignarObjeto(menuPausa, "botonReiniciar", btnReiniciarPausa);
        AsignarObjeto(menuPausa, "botonSalir", btnSalir);
        AsignarObjeto(menuPausa, "sliderVolumen", sliderVolumen);
        AsignarObjeto(menuPausa, "textoValorVolumen", txtValorVolumen);
        AsignarObjeto(menuPausa, "sliderSensibilidad", sliderSensibilidad);
        AsignarObjeto(menuPausa, "textoValorSensibilidad", txtValorSensibilidad);
        AsignarObjeto(menuPausa, "botonCalidadBaja", btnCalidadBaja);
        AsignarObjeto(menuPausa, "botonCalidadMedia", btnCalidadMedia);
        AsignarObjeto(menuPausa, "botonCalidadAlta", btnCalidadAlta);
        AsignarObjeto(menuPausa, "textoCalidadActual", txtCalidadActual);
        AsignarObjeto(menuPausa, "botonVolver", btnVolverOpciones);
    }

    static GameObject CrearInterfazMenuPausa(Transform canvas, Font fuente,
        out GameObject panelPrincipal, out GameObject panelOpciones,
        out Button btnContinuar, out Button btnOpciones, out Button btnReiniciar, out Button btnSalir,
        out Slider sliderVolumen, out Text txtValorVolumen,
        out Slider sliderSensibilidad, out Text txtValorSensibilidad,
        out Button btnCalidadBaja, out Button btnCalidadMedia, out Button btnCalidadAlta,
        out Text txtCalidadActual, out Button btnVolver)
    {
        Image fondoPausa = CrearPanel(canvas, "PanelPausa", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            new Color(0f, 0f, 0f, 0.78f));

        // Tarjeta principal de pausa.
        Image tarjetaPrincipal = CrearPanel(fondoPausa.transform, "TarjetaPausaPrincipal",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 470f),
            new Color(0.11f, 0.13f, 0.17f, 0.96f));
        panelPrincipal = tarjetaPrincipal.gameObject;

        CrearTexto(tarjetaPrincipal.transform, "TituloPausa", "PAUSA", fuente, 40, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0f, 0.80f), new Vector2(1f, 0.96f), new Vector2(20f, 0f), new Vector2(-20f, 0f));
        CrearTexto(tarjetaPrincipal.transform, "SubtituloPausa", "Simulacro de Evacuación FICCT", fuente, 18,
            TextAnchor.MiddleCenter, new Color(0.76f, 0.80f, 0.86f),
            new Vector2(0f, 0.72f), new Vector2(1f, 0.82f), new Vector2(20f, 0f), new Vector2(-20f, 0f));

        btnContinuar = CrearBotonColor(tarjetaPrincipal.transform, "BotonContinuar", "CONTINUAR", fuente,
            new Vector2(0.5f, 0.61f), new Vector2(360f, 54f), new Color(0.16f, 0.56f, 0.82f, 1f));
        btnOpciones = CrearBotonColor(tarjetaPrincipal.transform, "BotonOpciones", "OPCIONES", fuente,
            new Vector2(0.5f, 0.46f), new Vector2(360f, 54f), new Color(0.20f, 0.28f, 0.38f, 1f));
        btnReiniciar = CrearBotonColor(tarjetaPrincipal.transform, "BotonReiniciarPausa", "REINICIAR SIMULACRO", fuente,
            new Vector2(0.5f, 0.31f), new Vector2(360f, 54f), new Color(0.24f, 0.30f, 0.38f, 1f));
        btnSalir = CrearBotonColor(tarjetaPrincipal.transform, "BotonSalir", "SALIR", fuente,
            new Vector2(0.5f, 0.16f), new Vector2(360f, 54f), new Color(0.58f, 0.18f, 0.18f, 1f));

        CrearTexto(tarjetaPrincipal.transform, "AyudaPausa", "Esc / Start: reanudar   |   Flechas / Mando: navegar",
            fuente, 15, TextAnchor.MiddleCenter, new Color(0.68f, 0.72f, 0.78f),
            new Vector2(0f, 0.02f), new Vector2(1f, 0.09f), new Vector2(16f, 0f), new Vector2(-16f, 0f));

        // Tarjeta de opciones (oculta hasta pulsar Opciones).
        Image tarjetaOpciones = CrearPanel(fondoPausa.transform, "TarjetaPausaOpciones",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 520f),
            new Color(0.11f, 0.13f, 0.17f, 0.96f));
        panelOpciones = tarjetaOpciones.gameObject;

        CrearTexto(tarjetaOpciones.transform, "TituloOpciones", "OPCIONES", fuente, 36, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0f, 0.84f), new Vector2(1f, 0.97f), new Vector2(20f, 0f), new Vector2(-20f, 0f));

        // Fila 1: Volumen general.
        CrearTexto(tarjetaOpciones.transform, "EtiquetaVolumen", "Volumen general", fuente, 21, TextAnchor.MiddleLeft, Color.white,
            new Vector2(0.08f, 0.72f), new Vector2(0.72f, 0.81f), Vector2.zero, Vector2.zero);
        txtValorVolumen = CrearTexto(tarjetaOpciones.transform, "ValorVolumen", "100%", fuente, 21, TextAnchor.MiddleRight,
            new Color(0.55f, 0.88f, 1f), new Vector2(0.72f, 0.72f), new Vector2(0.92f, 0.81f), Vector2.zero, Vector2.zero);
        sliderVolumen = CrearSliderOpcion(tarjetaOpciones.transform, "SliderVolumen", 0f, 1f, 1f,
            new Vector2(0.08f, 0.64f), new Vector2(0.92f, 0.71f));

        // Fila 2: Sensibilidad del mouse.
        CrearTexto(tarjetaOpciones.transform, "EtiquetaSensibilidad", "Sensibilidad del mouse", fuente, 21, TextAnchor.MiddleLeft, Color.white,
            new Vector2(0.08f, 0.51f), new Vector2(0.72f, 0.60f), Vector2.zero, Vector2.zero);
        txtValorSensibilidad = CrearTexto(tarjetaOpciones.transform, "ValorSensibilidad", "0.12", fuente, 21, TextAnchor.MiddleRight,
            new Color(0.55f, 0.88f, 1f), new Vector2(0.72f, 0.51f), new Vector2(0.92f, 0.60f), Vector2.zero, Vector2.zero);
        sliderSensibilidad = CrearSliderOpcion(tarjetaOpciones.transform, "SliderSensibilidad", 0.03f, 0.40f, 0.12f,
            new Vector2(0.08f, 0.43f), new Vector2(0.92f, 0.50f));

        // Fila 3: Calidad gráfica (Baja / Media / Alta).
        txtCalidadActual = CrearTexto(tarjetaOpciones.transform, "EtiquetaCalidad", "Calidad gráfica: Media", fuente, 21,
            TextAnchor.MiddleLeft, Color.white, new Vector2(0.08f, 0.31f), new Vector2(0.92f, 0.39f), Vector2.zero, Vector2.zero);

        Color colorCalidad = new Color(0.18f, 0.24f, 0.32f, 1f);
        btnCalidadBaja = CrearBotonColor(tarjetaOpciones.transform, "BotonCalidadBaja", "BAJA", fuente,
            new Vector2(0.22f, 0.24f), new Vector2(155f, 48f), colorCalidad);
        btnCalidadMedia = CrearBotonColor(tarjetaOpciones.transform, "BotonCalidadMedia", "MEDIA", fuente,
            new Vector2(0.50f, 0.24f), new Vector2(155f, 48f), new Color(0.16f, 0.56f, 0.82f, 1f));
        btnCalidadAlta = CrearBotonColor(tarjetaOpciones.transform, "BotonCalidadAlta", "ALTA", fuente,
            new Vector2(0.78f, 0.24f), new Vector2(155f, 48f), colorCalidad);

        // Botón Volver.
        btnVolver = CrearBotonColor(tarjetaOpciones.transform, "BotonVolver", "VOLVER", fuente,
            new Vector2(0.5f, 0.09f), new Vector2(280f, 52f), new Color(0.22f, 0.30f, 0.40f, 1f));

        panelOpciones.SetActive(false);
        fondoPausa.gameObject.SetActive(false);
        return fondoPausa.gameObject;
    }

    static Slider CrearSliderOpcion(Transform padre, string nombre, float min, float max, float valorInicial,
        Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject sliderObj = new GameObject(nombre);
        sliderObj.transform.SetParent(padre, false);
        RectTransform rt = sliderObj.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        GameObject fondoObj = new GameObject("Background");
        fondoObj.transform.SetParent(sliderObj.transform, false);
        RectTransform rtFondo = fondoObj.AddComponent<RectTransform>();
        rtFondo.anchorMin = new Vector2(0f, 0.28f);
        rtFondo.anchorMax = new Vector2(1f, 0.72f);
        rtFondo.offsetMin = Vector2.zero;
        rtFondo.offsetMax = Vector2.zero;
        Image imgFondo = fondoObj.AddComponent<Image>();
        imgFondo.color = new Color(0.22f, 0.25f, 0.30f, 1f);

        GameObject areaFill = new GameObject("FillArea");
        areaFill.transform.SetParent(sliderObj.transform, false);
        RectTransform rtAreaFill = areaFill.AddComponent<RectTransform>();
        rtAreaFill.anchorMin = new Vector2(0f, 0.28f);
        rtAreaFill.anchorMax = new Vector2(1f, 0.72f);
        rtAreaFill.offsetMin = new Vector2(4f, 0f);
        rtAreaFill.offsetMax = new Vector2(-4f, 0f);

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(areaFill.transform, false);
        RectTransform rtFill = fillObj.AddComponent<RectTransform>();
        rtFill.anchorMin = Vector2.zero;
        rtFill.anchorMax = Vector2.one;
        rtFill.offsetMin = Vector2.zero;
        rtFill.offsetMax = Vector2.zero;
        Image imgFill = fillObj.AddComponent<Image>();
        imgFill.color = new Color(0.16f, 0.56f, 0.82f, 1f);

        GameObject areaHandle = new GameObject("HandleSlideArea");
        areaHandle.transform.SetParent(sliderObj.transform, false);
        RectTransform rtAreaHandle = areaHandle.AddComponent<RectTransform>();
        rtAreaHandle.anchorMin = Vector2.zero;
        rtAreaHandle.anchorMax = Vector2.one;
        rtAreaHandle.offsetMin = new Vector2(12f, 0f);
        rtAreaHandle.offsetMax = new Vector2(-12f, 0f);

        GameObject handleObj = new GameObject("Handle");
        handleObj.transform.SetParent(areaHandle.transform, false);
        RectTransform rtHandle = handleObj.AddComponent<RectTransform>();
        rtHandle.anchorMin = new Vector2(0f, 0f);
        rtHandle.anchorMax = new Vector2(0f, 1f);
        rtHandle.anchoredPosition = Vector2.zero;
        rtHandle.sizeDelta = new Vector2(22f, 0f);
        Image imgHandle = handleObj.AddComponent<Image>();
        imgHandle.color = Color.white;

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.interactable = true;
        slider.targetGraphic = imgHandle;
        slider.fillRect = rtFill;
        slider.handleRect = rtHandle;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = valorInicial;

        ColorBlock cb = slider.colors;
        cb.normalColor = new Color(0.90f, 0.94f, 0.98f, 1f);
        cb.highlightedColor = new Color(0.55f, 0.88f, 1f, 1f);
        cb.selectedColor = new Color(1f, 0.92f, 0.35f, 1f);
        cb.pressedColor = new Color(0.35f, 0.72f, 0.95f, 1f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        slider.colors = cb;
        return slider;
    }

    static Slider CrearSliderVida(Transform padre)
    {
        GameObject sliderObj = new GameObject("BarraVida");
        sliderObj.transform.SetParent(padre, false);
        RectTransform rt = sliderObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.14f);
        rt.anchorMax = new Vector2(1f, 0.48f);
        rt.offsetMin = new Vector2(14f, 0f);
        rt.offsetMax = new Vector2(-14f, 0f);

        Image fondo = sliderObj.AddComponent<Image>();
        fondo.color = new Color(0.25f, 0.1f, 0.1f, 0.9f);

        GameObject area = new GameObject("FillArea");
        area.transform.SetParent(sliderObj.transform, false);
        RectTransform rtArea = area.AddComponent<RectTransform>();
        rtArea.anchorMin = Vector2.zero;
        rtArea.anchorMax = Vector2.one;
        rtArea.offsetMin = new Vector2(3f, 3f);
        rtArea.offsetMax = new Vector2(-3f, -3f);

        GameObject relleno = new GameObject("Fill");
        relleno.transform.SetParent(area.transform, false);
        RectTransform rtFill = relleno.AddComponent<RectTransform>();
        rtFill.anchorMin = Vector2.zero;
        rtFill.anchorMax = Vector2.one;
        rtFill.offsetMin = Vector2.zero;
        rtFill.offsetMax = Vector2.zero;
        Image imgFill = relleno.AddComponent<Image>();
        imgFill.color = new Color(0.2f, 0.85f, 0.3f, 1f);

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.fillRect = rtFill;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.value = 100f;
        return slider;
    }

    static Image CrearPanel(Transform padre, string nombre, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pos, Vector2 tamano, Color color)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = pos;
        rt.sizeDelta = tamano;
        Image img = obj.AddComponent<Image>();
        img.color = color;
        return img;
    }

    static Text CrearTexto(Transform padre, string nombre, string contenido, Font fuente, int tamano,
        TextAnchor alineacion, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;

        Text txt = obj.AddComponent<Text>();
        txt.text = contenido;
        txt.font = fuente;
        txt.fontSize = tamano;
        txt.alignment = alineacion;
        txt.color = color;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    static Button CrearBoton(Transform padre, string nombre, string etiqueta, Font fuente, Vector2 anchor, Vector2 tamano)
    {
        return CrearBotonColor(padre, nombre, etiqueta, fuente, anchor, tamano, new Color(0.16f, 0.56f, 0.82f, 1f));
    }

    static Button CrearBotonColor(Transform padre, string nombre, string etiqueta, Font fuente,
        Vector2 anchor, Vector2 tamano, Color colorBase)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = tamano;

        Image img = obj.AddComponent<Image>();
        img.color = Color.white;

        Button btn = obj.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = colorBase;
        cb.highlightedColor = Color.Lerp(colorBase, Color.white, 0.22f);
        cb.selectedColor = Color.Lerp(colorBase, Color.white, 0.28f);
        cb.pressedColor = colorBase * 0.8f;
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        CrearTexto(obj.transform, "TextoBoton", etiqueta, fuente, 22, TextAnchor.MiddleCenter, Color.white,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    // -------------------------------------------------------------------------
    // SISTEMAS CENTRALES
    // -------------------------------------------------------------------------

    static void ConfigurarSistemas(GameObject raiz, Light sol, List<Light> lucesNormales,
        List<Renderer> lamparasNormales, List<Light> lucesEmergencia, Material matApagado,
        Material matParticulaHumo, List<Fuego> focosPropagacion, List<ParticleSystem> emisoresHumo,
        List<int> pisosEmisoresHumo, RawImage vinetaHumo, SaludJugador salud, ControladorPrimeraPersona controlador,
        InteraccionJugador interaccion, ExtintorJugador extintorJugador, PantallaResultados pantallaResultados)
    {
        AudioSource sirena = raiz.AddComponent<AudioSource>();
        sirena.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RutaAudioAlarma);
        sirena.loop = true;
        sirena.playOnAwake = false;
        sirena.spatialBlend = 0f;
        sirena.volume = 0.55f;

        GestorEmergencia emergencia = raiz.AddComponent<GestorEmergencia>();
        AsignarFloat(emergencia, "segundosAntesDeEmpezar", 4f);
        AsignarBool(emergencia, "alarmaPorPulsador", true);
        AsignarFloat(emergencia, "segundosAlarmaAutomatica", 45f);
        AsignarObjeto(emergencia, "sirena", sirena);

        // Humo ambiente sincronizado con GestorHumo y DanoHumo: no cubre el punto de inicio en los primeros 60 s.
        HumoAmbiente humo = raiz.AddComponent<HumoAmbiente>();
        AsignarBool(humo, "escucharGestor", true);
        AsignarFloat(humo, "retrasoSegundos", 35f);
        AsignarFloat(humo, "densidadMaxima", 0.04f);
        AsignarFloat(humo, "segundosHastaMaximo", 35f);

        // Curva única 0..1 que sincroniza partículas de pasillos/escaleras, niebla global y viñeta HUD.
        GestorHumo gestorHumo = raiz.AddComponent<GestorHumo>();
        AsignarObjeto(gestorHumo, "humoAmbiente", humo);
        AsignarObjeto(gestorHumo, "controladorJugador", controlador);
        AsignarObjeto(gestorHumo, "vinetaHumo", vinetaHumo);
        AsignarObjeto(gestorHumo, "materialHumo", matParticulaHumo);
        AsignarArrayObjetos(gestorHumo, "emisoresHumo", emisoresHumo);
        AsignarArrayInts(gestorHumo, "pisosEmisores", pisosEmisoresHumo);
        AsignarFloat(gestorHumo, "retrasoInicio", 35f);
        AsignarFloat(gestorHumo, "segundosHastaMaximo", 35f);
        AsignarFloat(gestorHumo, "retrasoPiso3", 10f);
        AsignarFloat(gestorHumo, "retrasoPiso4", 20f);
        AsignarFloat(gestorHumo, "alturaPiso", AlturaPiso);
        AsignarBounds(gestorHumo, "zonaInterior", new Bounds(new Vector3(0f, 8.75f, 0f), new Vector3(48f, 17.5f, 18f)));

        LucesAlarma lucesAlarma = raiz.AddComponent<LucesAlarma>();
        AsignarArrayObjetos(lucesAlarma, "luces", lucesEmergencia);
        AsignarObjeto(lucesAlarma, "sol", sol);
        AsignarBool(lucesAlarma, "escucharGestor", true);
        AsignarArrayObjetos(lucesAlarma, "lucesNormales", lucesNormales);
        AsignarArrayObjetos(lucesAlarma, "lamparasNormales", lamparasNormales);
        AsignarObjeto(lucesAlarma, "materialApagado", matApagado);
        AsignarFloat(lucesAlarma, "intensidadMinima", 1.1f);
        AsignarFloat(lucesAlarma, "intensidadMaxima", 4.5f);
        AsignarFloat(lucesAlarma, "velocidad", 2.5f);
        AsignarFloat(lucesAlarma, "intendidadSolEmergencia", 0.25f);
        AsignarFloat(lucesAlarma, "intensidadCieloEmergencia", 0.25f);
        AsignarFloat(lucesAlarma, "factorAmbienteEmergencia", 0.35f);

        PropagacionFuego propagacion = raiz.AddComponent<PropagacionFuego>();
        AsignarArrayObjetos(propagacion, "focosSecundarios", focosPropagacion);
        AsignarFloat(propagacion, "intervaloSegundos", 15f);

        GestorSimulacro simulacro = raiz.AddComponent<GestorSimulacro>();
        AsignarObjeto(simulacro, "saludJugador", salud);
        AsignarObjeto(simulacro, "controladorJugador", controlador);
        AsignarObjeto(simulacro, "interaccionJugador", interaccion);
        AsignarObjeto(simulacro, "extintorJugador", extintorJugador);
        AsignarObjeto(simulacro, "pantallaResultados", pantallaResultados);
        AsignarInt(simulacro, "rescatesRequeridos", 3);
    }

    // -------------------------------------------------------------------------
    // UTILIDADES
    // -------------------------------------------------------------------------

    static GameObject CrearCaja(string nombre, Vector3 pos, Vector3 escala, Transform padre, int capa, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = nombre;
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        obj.transform.localScale = escala;
        obj.GetComponent<MeshFilter>().sharedMesh = MallaCajaUV(escala);
        obj.layer = capa;
        obj.isStatic = true;
        if (mat != null)
        {
            obj.GetComponent<Renderer>().sharedMaterial = mat;
        }
        return obj;
    }

    static Transform CrearPunto(Transform padre, string nombre, Vector3 pos)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        return obj.transform;
    }

    static int ObtenerCapa(string nombre, int respaldo)
    {
        int capa = LayerMask.NameToLayer(nombre);
        return capa >= 0 ? capa : respaldo;
    }

    static void AsegurarCarpeta(string rutaAssets)
    {
        if (AssetDatabase.IsValidFolder(rutaAssets))
        {
            return;
        }
        string[] partes = rutaAssets.Split('/');
        string actual = partes[0];
        for (int i = 1; i < partes.Length; i++)
        {
            string siguiente = $"{actual}/{partes[i]}";
            if (!AssetDatabase.IsValidFolder(siguiente))
            {
                AssetDatabase.CreateFolder(actual, partes[i]);
            }
            actual = siguiente;
        }
    }

    static void AgregarEscenaPrimeraEnBuildSettings(string ruta)
    {
        List<EditorBuildSettingsScene> escenas = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(ruta, true)
        };

        foreach (EditorBuildSettingsScene existente in EditorBuildSettings.scenes)
        {
            if (existente.path != ruta && File.Exists(existente.path))
            {
                escenas.Add(existente);
            }
        }

        EditorBuildSettings.scenes = escenas.ToArray();
    }

    static void AsignarObjeto(Object objetivo, string propiedad, Object valor)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null)
        {
            sp.objectReferenceValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void AsignarFloat(Object objetivo, string propiedad, float valor)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null)
        {
            sp.floatValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void AsignarInt(Object objetivo, string propiedad, int valor)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null)
        {
            sp.intValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void AsignarBool(Object objetivo, string propiedad, bool valor)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null)
        {
            sp.boolValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void AsignarString(Object objetivo, string propiedad, string valor)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null)
        {
            sp.stringValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void AsignarBounds(Object objetivo, string propiedad, Bounds valor)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null)
        {
            sp.boundsValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void AsignarArrayObjetos<T>(Object objetivo, string propiedad, IList<T> valores) where T : Object
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null && sp.isArray)
        {
            sp.arraySize = valores.Count;
            for (int i = 0; i < valores.Count; i++)
            {
                sp.GetArrayElementAtIndex(i).objectReferenceValue = valores[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void AsignarArrayInts(Object objetivo, string propiedad, IList<int> valores)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null && sp.isArray)
        {
            sp.arraySize = valores.Count;
            for (int i = 0; i < valores.Count; i++)
            {
                sp.GetArrayElementAtIndex(i).intValue = valores[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
