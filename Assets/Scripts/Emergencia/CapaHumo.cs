using UnityEngine;

// Humo que se acumula bajo el techo de cada piso y va bajando con el tiempo, como en un incendio real.
// Los pisos de arriba se llenan antes. La cabeza del jugador "está en el humo" cuando queda por encima
// de la base de la capa: ahí no puede correr, camina más lento y pierde vida (ver DanoHumo y EstadoJugador).
public class CapaHumo : MonoBehaviour
{
    public static CapaHumo Instancia { get; private set; }

    [SerializeField] int pisos = 5;
    [SerializeField] float alturaPiso = 3.5f;
    [SerializeField] float alturaTecho = 3.3f;
    [SerializeField] float segundosHastaCapaPiso2 = 40f;   // no cubre el inicio del jugador en el primer minuto
    [SerializeField] float adelantoPorPiso = 8f;          // cada piso más arriba empieza 10 s antes
    [SerializeField] float segundosDescenso = 120f;        // tiempo que tarda la base en bajar del techo al piso
    [SerializeField] Bounds zonaInterior = new Bounds(new Vector3(0f, 8.75f, 0f), new Vector3(48f, 17.5f, 18f));

    float inicioIncendio = -1f;
    float tiempoEfectivo;   // avanza más lento con puertas cortafuego cerradas

    // Cada puerta cortafuego cerrada frena la bajada del humo un 30 % (mínimo 35 % de la velocidad).
    public static float FactorVelocidad => Mathf.Max(0.35f, 1f - 0.3f * PuertaCortafuego.PuertasCerradasActivas);
    Transform[] losas;
    Renderer[] renderers;
    Material[] materiales;

    void Awake()
    {
        Instancia = this;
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
    }

    void Start()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += AlIniciarIncendio;
        }
        CrearLosasVisuales();
    }

    void AlIniciarIncendio()
    {
        inicioIncendio = Time.time;
        tiempoEfectivo = 0f;
    }

    public int PisoDeAltura(float y)
    {
        return Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) / alturaPiso), 0, pisos - 1);
    }

    // Altura de mundo de la base de la capa de humo de un piso (igual al techo si todavía no hay humo).
    public float BaseMundo(int piso)
    {
        float suelo = piso * alturaPiso;
        if (inicioIncendio < 0f)
        {
            return suelo + alturaTecho;
        }
        float inicioPiso = segundosHastaCapaPiso2 - (piso - 1) * adelantoPorPiso;
        float k = Mathf.Clamp01((tiempoEfectivo - inicioPiso) / Mathf.Max(1f, segundosDescenso));
        float suave = k * k * (3f - 2f * k);
        return suelo + Mathf.Lerp(alturaTecho, 0f, suave);
    }

    // true si la cabeza (yCabeza, en mundo) está dentro del humo del piso donde están los pies.
    public bool CabezaEnHumo(Vector3 pies, float yCabeza, out float profundidad)
    {
        profundidad = 0f;
        if (inicioIncendio < 0f || !zonaInterior.Contains(pies) || ZonaSegura.Contiene(pies) || ZonaAireLibre.Contiene(pies))
        {
            return false;
        }
        int piso = PisoDeAltura(pies.y);
        if (piso == 0)
        {
            return false;   // la planta baja es galería abierta: el humo se va
        }
        profundidad = yCabeza - BaseMundo(piso);
        return profundidad > 0f;
    }

    // Una losa translúcida por piso, desde la base de la capa hasta el techo.
    void CrearLosasVisuales()
    {
        Material origen = GestorHumo.Instancia != null ? GestorHumo.Instancia.MaterialHumo : null;
        if (origen == null)
        {
            return;
        }
        losas = new Transform[pisos];
        renderers = new Renderer[pisos];
        materiales = new Material[pisos];
        for (int i = 0; i < pisos; i++)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = $"CapaHumo_Piso{i + 1}";
            obj.transform.SetParent(transform, false);
            Destroy(obj.GetComponent<Collider>());

            Material mat = new Material(origen);
            mat.mainTexture = null;
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            Renderer r = obj.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            losas[i] = obj.transform;
            renderers[i] = r;
            materiales[i] = mat;
            obj.SetActive(false);
        }
    }

    void Update()
    {
        if (inicioIncendio >= 0f)
        {
            tiempoEfectivo += Time.deltaTime * FactorVelocidad;
        }
    }

    void LateUpdate()
    {
        if (losas == null)
        {
            return;
        }
        for (int i = 0; i < pisos; i++)
        {
            float baseMundo = BaseMundo(i);
            float tope = i * alturaPiso + alturaTecho;
            float alto = tope - baseMundo;
            bool visible = i > 0 && inicioIncendio >= 0f && alto > 0.05f;
            if (losas[i].gameObject.activeSelf != visible)
            {
                losas[i].gameObject.SetActive(visible);
            }
            if (!visible)
            {
                continue;
            }
            // En el piso 1 la capa no cubre el balcón (al aire libre, X < -19.3).
            float recorte = i == 1 ? 4.8f : 0f;
            losas[i].position = new Vector3(recorte * 0.5f, baseMundo + alto * 0.5f, 0f);
            losas[i].localScale = new Vector3(zonaInterior.size.x - 2f - recorte, alto, zonaInterior.size.z - 1f);

            float alfa = 0.16f + 0.30f * Mathf.Clamp01(alto / 2.2f);
            Color color = new Color(0.17f, 0.17f, 0.19f, alfa);
            if (materiales[i].HasProperty("_BaseColor")) materiales[i].SetColor("_BaseColor", color);
            if (materiales[i].HasProperty("_Color")) materiales[i].SetColor("_Color", color);
        }
    }
}

// Crea en la escena FICCT los sistemas de peligro sin depender del constructor de escena.
static class ArranquePeligros
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        if (Object.FindFirstObjectByType<GestorEmergencia>() == null
            || Object.FindFirstObjectByType<ControladorPrimeraPersona>() == null
            || Object.FindFirstObjectByType<CapaHumo>() != null)
        {
            return;
        }
        GameObject raiz = new GameObject("SistemasPeligro");
        raiz.AddComponent<CapaHumo>();
        raiz.AddComponent<EstadoJugador>();
        raiz.AddComponent<DerrumbeEstructural>();
    }
}
