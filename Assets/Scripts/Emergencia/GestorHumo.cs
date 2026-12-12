using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Controla la curva única (0..1) de densidad de humo en el edificio FICCT:
// - Respeta los primeros 60 s libres de humo general en el punto de inicio del jugador.
// - Espesa gradualmente las partículas en pasillos y escaleras, llegando algo más tarde a pisos altos.
// - Sincroniza la niebla global (HumoAmbiente) y la viñeta/oscurecimiento del HUD (más fuerte de pie que agachado).
// - Genera por código la textura suave de humo y la comparte entre todos los emisores y fuegos (sin sombras ni colisiones).
public class GestorHumo : MonoBehaviour
{
    public static GestorHumo Instancia { get; private set; }

    [Header("Referencias")]
    [SerializeField] HumoAmbiente humoAmbiente;
    [SerializeField] ControladorPrimeraPersona controladorJugador;
    [SerializeField] RawImage vinetaHumo;
    [SerializeField] Material materialHumo;
    [SerializeField] ParticleSystem[] emisoresHumo;
    [SerializeField] int[] pisosEmisores;

    [Header("Curva y tiempos (s)")]
    [SerializeField] AnimationCurve curvaIntensidad = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [SerializeField] float retrasoInicio = 60f;
    [SerializeField] float segundosHastaMaximo = 60f;
    [SerializeField] float retrasoPiso3 = 10f;
    [SerializeField] float retrasoPiso4 = 20f;
    [SerializeField] float alturaPiso = 3.5f;
    [SerializeField] Bounds zonaInterior = new Bounds(new Vector3(0f, 7f, 0f), new Vector3(38f, 16f, 20.5f));

    [Header("Emisores de pasillos y escaleras")]
    [SerializeField] float tasaEmisionMinima = 1.8f;
    [SerializeField] float tasaEmisionMaxima = 12f;
    [SerializeField] float tamanoMinimo = 1.5f;
    [SerializeField] float tamanoMaximo = 3.1f;
    [SerializeField] float alfaParticulaMin = 0.12f;
    [SerializeField] float alfaParticulaMax = 0.38f;

    [Header("Viñeta HUD")]
    [SerializeField] Color colorVineta = new Color(0.12f, 0.12f, 0.14f, 1f);
    [SerializeField] float alfaVinetaDePie = 0.56f;
    [SerializeField] float alfaVinetaAgachado = 0.22f;

    Texture2D texturaHumo;
    Texture2D texturaVineta;
    Material materialRuntime;

    float tiempoInicioIncendio = -1f;
    float intensidadGlobal;
    float factorCalidad = 1f;
    float alfaVinetaActual;
    float intensidadNieblaActual;
    bool iniciado;

    public float IntensidadGlobal => intensidadGlobal;
    public Material MaterialHumo => materialRuntime;
    public float FactorCalidad => factorCalidad;

    void Awake()
    {
        Instancia = this;

        if (curvaIntensidad == null || curvaIntensidad.length == 0)
        {
            curvaIntensidad = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }

        PrepararMaterialYTexturas();
        ConfigurarEmisoresIniciales();

        if (humoAmbiente != null)
        {
            humoAmbiente.EstablecerControlExterno(true);
            humoAmbiente.AplicarIntensidad(0f);
        }

        if (vinetaHumo != null)
        {
            vinetaHumo.texture = texturaVineta;
            vinetaHumo.raycastTarget = false;
            Color c = colorVineta;
            c.a = 0f;
            vinetaHumo.color = c;
        }
    }

    void Start()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += AlIniciarIncendio;
            if (GestorEmergencia.Instancia.IncendioActivo)
            {
                AlIniciarIncendio();
            }
        }

        // Comparte el material procedural de humo con todos los focos de fuego de la escena.
        if (materialRuntime != null)
        {
            for (int i = 0; i < Fuego.Todos.Count; i++)
            {
                if (Fuego.Todos[i] != null)
                {
                    Fuego.Todos[i].AplicarMaterialHumo(materialRuntime);
                }
            }
        }
    }

    void OnDestroy()
    {
        if (Instancia == this)
        {
            Instancia = null;
        }
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio -= AlIniciarIncendio;
        }
        if (materialRuntime != null) Destroy(materialRuntime);
        if (texturaHumo != null) Destroy(texturaHumo);
        if (texturaVineta != null) Destroy(texturaVineta);
    }

    void AlIniciarIncendio()
    {
        if (iniciado)
        {
            return;
        }
        iniciado = true;
        tiempoInicioIncendio = Time.time;
    }

    public void EstablecerFactorCalidad(float factor)
    {
        factorCalidad = Mathf.Clamp(factor, 0.35f, 1f);
    }

    // Devuelve la intensidad (0..1) del humo en el piso indicado (0 = Piso 1 ... 3 = Piso 4).
    public float ObtenerIntensidadPiso(int piso)
    {
        if (!iniciado || tiempoInicioIncendio < 0f)
        {
            return 0f;
        }

        float retrasoPiso = ObtenerRetrasoPiso(piso);
        float transcurrido = Time.time - tiempoInicioIncendio - (retrasoInicio + retrasoPiso);
        if (transcurrido <= 0f)
        {
            return 0f;
        }

        float t = Mathf.Clamp01(transcurrido / Mathf.Max(1f, segundosHastaMaximo));
        return Mathf.Clamp01(curvaIntensidad.Evaluate(t));
    }

    // Devuelve la intensidad (0..1) del humo en una posición del mundo.
    public float ObtenerIntensidadEnPosicion(Vector3 posicion)
    {
        if (!iniciado || ZonaSegura.Contiene(posicion) || !zonaInterior.Contains(posicion) || ZonaAireLibre.Contiene(posicion))
        {
            return 0f;
        }

        int piso = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, posicion.y + 0.3f) / Mathf.Max(0.5f, alturaPiso)), 0, 4);
        return ObtenerIntensidadPiso(piso);
    }

    float ObtenerRetrasoPiso(int piso)
    {
        if (piso <= 1) return 0f;
        if (piso == 2) return retrasoPiso3;
        return retrasoPiso4;
    }

    void Update()
    {
        if (MenuPausa.EstaPausado || Time.timeScale <= 0f)
        {
            return;
        }

        if (!iniciado && GestorEmergencia.Instancia != null && GestorEmergencia.Instancia.IncendioActivo)
        {
            AlIniciarIncendio();
        }

        intensidadGlobal = ObtenerIntensidadPiso(0);

        ActualizarEmisores();
        ActualizarNieblaYVineta();
    }

    void ActualizarEmisores()
    {
        if (emisoresHumo == null)
        {
            return;
        }

        for (int i = 0; i < emisoresHumo.Length; i++)
        {
            ParticleSystem ps = emisoresHumo[i];
            if (ps == null)
            {
                continue;
            }

            int piso = (pisosEmisores != null && i < pisosEmisores.Length) ? pisosEmisores[i] : 0;
            float intensidad = ObtenerIntensidadPiso(piso);

            ParticleSystem.EmissionModule emision = ps.emission;
            if (intensidad <= 0.005f)
            {
                emision.rateOverTime = 0f;
                if (ps.isPlaying)
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
                continue;
            }

            if (!ps.isPlaying)
            {
                ps.Play(false);
            }

            float tasa = Mathf.Lerp(tasaEmisionMinima, tasaEmisionMaxima, intensidad) * factorCalidad;
            emision.rateOverTime = tasa;

            ParticleSystem.MainModule principal = ps.main;
            float tamano = Mathf.Lerp(tamanoMinimo, tamanoMaximo, intensidad);
            principal.startSize = new ParticleSystem.MinMaxCurve(tamano * 0.82f, tamano * 1.18f);

            float alfa = Mathf.Lerp(alfaParticulaMin, alfaParticulaMax, intensidad);
            Color claro = new Color(0.32f, 0.32f, 0.34f, alfa);
            Color oscuro = new Color(0.18f, 0.18f, 0.20f, alfa);
            principal.startColor = new ParticleSystem.MinMaxGradient(claro, oscuro);
        }
    }

    void ActualizarNieblaYVineta()
    {
        float objetivoNiebla = intensidadGlobal;
        float objetivoVineta = 0f;

        if (controladorJugador != null)
        {
            Vector3 pos = controladorJugador.transform.position;
            bool dentroEdificio = zonaInterior.Contains(pos) && !ZonaSegura.Contiene(pos) && !ZonaAireLibre.Contiene(pos);
            float intenLocal = dentroEdificio ? ObtenerIntensidadEnPosicion(pos) : 0f;

            // Dentro del edificio niebla y viñeta suben parejo; en el patio abierto la niebla se atenúa.
            objetivoNiebla = dentroEdificio ? intenLocal : intensidadGlobal * 0.22f;

            if (dentroEdificio && intenLocal > 0.01f)
            {
                float maxAlfa = controladorJugador.Agachado ? alfaVinetaAgachado : alfaVinetaDePie;
                objetivoVineta = intenLocal * maxAlfa;
            }
        }

        intensidadNieblaActual = Mathf.MoveTowards(intensidadNieblaActual, objetivoNiebla, 0.65f * Time.deltaTime);
        if (humoAmbiente != null)
        {
            humoAmbiente.AplicarIntensidad(intensidadNieblaActual);
        }

        if (vinetaHumo != null)
        {
            alfaVinetaActual = Mathf.MoveTowards(alfaVinetaActual, objetivoVineta, 1.1f * Time.deltaTime);
            Color c = colorVineta;
            c.a = alfaVinetaActual;
            vinetaHumo.color = c;
        }
    }

    // -------------------------------------------------------------------------
    // MATERIAL Y TEXTURAS PROCEDURALES (URP PARTICLES/UNLIT TRANSPARENTE)
    // -------------------------------------------------------------------------

    void PrepararMaterialYTexturas()
    {
        texturaHumo = CrearTexturaHumoProcedural(64);
        texturaVineta = CrearTexturaVinetaHumo(128);

        if (materialHumo != null)
        {
            materialRuntime = new Material(materialHumo);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            materialRuntime = shader != null ? new Material(shader) : null;
        }

        if (materialRuntime != null)
        {
            materialRuntime.name = "Mat_HumoRuntime";
            ConfigurarMaterialTransparente(materialRuntime);
            materialRuntime.mainTexture = texturaHumo;
            if (materialRuntime.HasProperty("_BaseMap")) materialRuntime.SetTexture("_BaseMap", texturaHumo);
            if (materialRuntime.HasProperty("_MainTex")) materialRuntime.SetTexture("_MainTex", texturaHumo);
        }
    }

    void ConfigurarEmisoresIniciales()
    {
        if (emisoresHumo == null)
        {
            return;
        }

        for (int i = 0; i < emisoresHumo.Length; i++)
        {
            ParticleSystem ps = emisoresHumo[i];
            if (ps == null)
            {
                continue;
            }

            ParticleSystem.EmissionModule emision = ps.emission;
            emision.rateOverTime = 0f;

            ParticleSystem.CollisionModule colision = ps.collision;
            colision.enabled = false;

            ParticleSystem.LightsModule luces = ps.lights;
            luces.enabled = false;

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                if (materialRuntime != null) renderer.sharedMaterial = materialRuntime;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.maxParticleSize = 0.85f;
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    public static void ConfigurarMaterialTransparente(Material mat)
    {
        if (mat == null)
        {
            return;
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.DisableKeyword("_ALPHATEST_ON");
    }

    static Texture2D CrearTexturaHumoProcedural(int tamano)
    {
        Texture2D tex = new Texture2D(tamano, tamano, TextureFormat.RGBA32, false);
        tex.name = "Tex_HumoProcedural";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] pixeles = new Color[tamano * tamano];
        float inv = 1f / (tamano - 1);

        for (int y = 0; y < tamano; y++)
        {
            float ny = y * inv * 2f - 1f;
            for (int x = 0; x < tamano; x++)
            {
                float nx = x * inv * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float radial = Mathf.Clamp01(1f - dist);
                float suave = radial * radial * (3f - 2f * radial);
                float ruido = Mathf.PerlinNoise(x * 0.14f + 3.1f, y * 0.14f + 7.4f);
                float alfa = Mathf.Clamp01(suave * (0.72f + 0.42f * ruido));
                float brillo = 0.78f + 0.22f * ruido;
                pixeles[y * tamano + x] = new Color(brillo, brillo, brillo, alfa);
            }
        }

        tex.SetPixels(pixeles);
        tex.Apply(false, true);
        return tex;
    }

    static Texture2D CrearTexturaVinetaHumo(int tamano)
    {
        Texture2D tex = new Texture2D(tamano, tamano, TextureFormat.RGBA32, false);
        tex.name = "Tex_VinetaHumo";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] pixeles = new Color[tamano * tamano];
        float inv = 1f / (tamano - 1);

        for (int y = 0; y < tamano; y++)
        {
            float ny = y * inv * 2f - 1f;
            float sesgoArriba = Mathf.Clamp01((ny + 0.2f) * 0.5f);
            for (int x = 0; x < tamano; x++)
            {
                float nx = x * inv * 2f - 1f;
                float dist = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny) / 1.35f);
                float borde = dist * dist * (3f - 2f * dist);
                float alfa = Mathf.Clamp01(0.22f + 0.68f * borde + 0.18f * sesgoArriba);
                pixeles[y * tamano + x] = new Color(1f, 1f, 1f, alfa);
            }
        }

        tex.SetPixels(pixeles);
        tex.Apply(false, true);
        return tex;
    }
}
