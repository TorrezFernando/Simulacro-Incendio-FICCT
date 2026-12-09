using UnityEngine;
using UnityEngine.UI;

// Cómo se siente el jugador según su vida y el humo:
//  - Menos vida = menos movilidad (más lento y sin correr) y la vista se oscurece y se nubla.
//  - Con la cabeza dentro del humo no se puede correr y se camina más lento.
//  - Un golpe estructural (techo que cae) o una caída desde un piso roto quita la mitad de la vida.
public class EstadoJugador : MonoBehaviour
{
    public static EstadoJugador Instancia { get; private set; }

    [SerializeField] float velocidadConHumo = 0.55f;
    [SerializeField] float vidaSinPenalizacion = 0.7f;   // por encima de este porcentaje camina normal
    [SerializeField] float velocidadConVidaMinima = 0.35f;
    [SerializeField] float vidaMinimaParaCorrer = 0.5f;

    ControladorPrimeraPersona controlador;
    SaludJugador salud;
    RawImage vineta;
    Image nube;
    Text aviso;
    Text textoAvisoHumo;
    float avisoHasta;
    float flashHasta;
    bool cabezaEnHumo;

    void Awake()
    {
        Instancia = this;
    }

    void Start()
    {
        controlador = FindFirstObjectByType<ControladorPrimeraPersona>();
        salud = FindFirstObjectByType<SaludJugador>();
        if (controlador != null)
        {
            controlador.AlAterrizar += AlAterrizar;
        }
        CrearInterfaz();
    }

    void OnDestroy()
    {
        if (Instancia == this)
        {
            Instancia = null;
        }
        if (controlador != null)
        {
            controlador.AlAterrizar -= AlAterrizar;
        }
    }

    // Aviso corto en pantalla (por ejemplo "¡El techo cede!").
    public static void Mostrar(string texto, float segundos)
    {
        if (Instancia == null || Instancia.aviso == null)
        {
            return;
        }
        Instancia.aviso.text = texto;
        Instancia.avisoHasta = Time.unscaledTime + segundos;
    }

    // Golpe grave: la mitad de la vida máxima (con unos segundos de gracia entre golpes).
    public void GolpeEstructural(string motivo)
    {
        if (salud == null || salud.Derrotado)
        {
            return;
        }
        if (salud.RecibirGolpeEstructural(0.5f))
        {
            flashHasta = Time.unscaledTime + 0.6f;
            Mostrar(motivo, 2.5f);
        }
    }

    void AlAterrizar(float caida)
    {
        GolpeEstructural("¡Caíste desde el piso de arriba!");
    }

    void Update()
    {
        if (controlador == null || salud == null)
        {
            return;
        }

        float fraccion = Mathf.Clamp01(salud.Vida / Mathf.Max(1f, salud.VidaMaxima));

        // Humo en la cabeza.
        cabezaEnHumo = false;
        float profundidad = 0f;
        if (CapaHumo.Instancia != null && controlador.Camara != null)
        {
            cabezaEnHumo = CapaHumo.Instancia.CabezaEnHumo(
                controlador.transform.position, controlador.Camara.position.y, out profundidad);
        }

        // Movilidad: la peor de las dos penalizaciones.
        float factorVida = fraccion >= vidaSinPenalizacion
            ? 1f
            : Mathf.Lerp(velocidadConVidaMinima, 1f, Mathf.SmoothStep(0f, 1f, fraccion / vidaSinPenalizacion));
        controlador.FactorVelocidad = Mathf.Min(factorVida, cabezaEnHumo ? velocidadConHumo : 1f);
        controlador.PuedeCorrer = !cabezaEnHumo && fraccion > vidaMinimaParaCorrer;

        ActualizarVista(fraccion, profundidad);
    }

    void ActualizarVista(float fraccion, float profundidad)
    {
        if (vineta == null)
        {
            return;
        }
        float falta = 1f - fraccion;

        // Se oscurece desde los bordes y se nubla (velo gris que respira) cuanto menos vida queda.
        float alfaVineta = Mathf.Clamp01(Mathf.Pow(falta, 1.3f) * 1.1f);
        float respiracion = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (1.2f + falta * 2.2f));
        float alfaNube = falta > 0.4f ? (falta - 0.4f) / 0.6f * (0.18f + 0.22f * respiracion) : 0f;
        if (cabezaEnHumo)
        {
            alfaNube += Mathf.Clamp01(profundidad / 1.2f) * 0.18f;
        }
        if (flashHasta > Time.unscaledTime)
        {
            alfaNube += 0.35f;
            alfaVineta = 1f;
        }

        vineta.color = new Color(0.02f, 0.02f, 0.03f, alfaVineta);
        nube.color = new Color(0.55f, 0.56f, 0.6f, Mathf.Clamp01(alfaNube));

        bool deDiPie = controlador != null && !controlador.Agachado;
        textoAvisoHumo.enabled = cabezaEnHumo && deDiPie;

        bool hayAviso = Time.unscaledTime < avisoHasta;
        aviso.enabled = hayAviso;
    }

    void CrearInterfaz()
    {
        GameObject lienzo = new GameObject("LienzoEstadoJugador");
        lienzo.transform.SetParent(transform, false);
        Canvas canvas = lienzo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        lienzo.AddComponent<GraphicRaycaster>().enabled = false;

        nube = CrearImagen(lienzo.transform, "Nube");
        nube.color = new Color(0.55f, 0.56f, 0.6f, 0f);

        vineta = new GameObject("Vineta", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        vineta.transform.SetParent(lienzo.transform, false);
        Estirar(vineta.rectTransform);
        vineta.texture = CrearTexturaVineta(128);
        vineta.raycastTarget = false;
        vineta.color = new Color(0.02f, 0.02f, 0.03f, 0f);

        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fuente == null)
        {
            fuente = Font.CreateDynamicFontFromOSFont("Arial", 18);
        }
        aviso = CrearTexto(lienzo.transform, "AvisoPeligro", fuente, 30, new Vector2(0.5f, 0.78f), new Color(1f, 0.82f, 0.25f));
        textoAvisoHumo = CrearTexto(lienzo.transform, "AvisoHumo", fuente, 24, new Vector2(0.5f, 0.68f), new Color(0.9f, 0.9f, 0.92f));
        textoAvisoHumo.text = "Humo: agachate (C)";
        aviso.enabled = false;
        textoAvisoHumo.enabled = false;
    }

    static Image CrearImagen(Transform padre, string nombre)
    {
        Image img = new GameObject(nombre, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(padre, false);
        Estirar(img.rectTransform);
        img.raycastTarget = false;
        return img;
    }

    static Text CrearTexto(Transform padre, string nombre, Font fuente, int tamano, Vector2 ancla, Color color)
    {
        Text t = new GameObject(nombre, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(padre, false);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = ancla;
        rt.sizeDelta = new Vector2(900f, 50f);
        rt.anchoredPosition = Vector2.zero;
        t.font = fuente;
        t.fontSize = tamano;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        Outline contorno = t.gameObject.AddComponent<Outline>();
        contorno.effectColor = new Color(0f, 0f, 0f, 0.85f);
        return t;
    }

    static void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // Círculo transparente en el centro y opaco en los bordes.
    static Texture2D CrearTexturaVineta(int tamano)
    {
        Texture2D tex = new Texture2D(tamano, tamano, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < tamano; y++)
        {
            for (int x = 0; x < tamano; x++)
            {
                float dx = (x + 0.5f) / tamano * 2f - 1f;
                float dy = (y + 0.5f) / tamano * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0.35f, 1.15f, d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }
}
