using UnityEngine;
using UnityEngine.Rendering;

// Luces de emergencia: al activarse apagan las luces normales,
// bajan el sol y el ambiente, y hacen latir las luces de emergencia.
public class LucesAlarma : MonoBehaviour
{
    [SerializeField] Light[] luces;                 // luces de emergencia
    [SerializeField] Light sol;
    [SerializeField] float intensidadMaxima = 4f;
    [SerializeField] float velocidad = 2f;
    [SerializeField] float intendidadSolEmergencia = 0.4f;
    [SerializeField] float intensidadCieloEmergencia = 0.3f;

    [Header("Simulacro FICCT")]
    [SerializeField] bool escucharGestor;           // se activa sola cuando suena la alarma
    [SerializeField] Light[] lucesNormales;
    [SerializeField] Renderer[] lamparasNormales;
    [SerializeField] Material materialApagado;
    [SerializeField] float intensidadMinima = 0f;
    [SerializeField] float factorAmbienteEmergencia = 1f;

    bool activas;

    void Awake()
    {
        foreach (Light luz in luces)
        {
            luz.enabled = false;
        }
    }

    void Start()
    {
        if (escucharGestor && GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma += Activar;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma -= Activar;
        }
    }

    public void Activar()
    {
        if (activas)
        {
            return;
        }
        activas = true;
        if (sol != null)
        {
            sol.intensity = intendidadSolEmergencia;
        }

        RenderSettings.ambientIntensity = intensidadCieloEmergencia;
        if (RenderSettings.ambientMode != AmbientMode.Skybox)
        {
            RenderSettings.ambientLight *= factorAmbienteEmergencia;
        }
        DynamicGI.UpdateEnvironment();

        // Se cortan las luces normales: quedan solo las de emergencia.
        if (lucesNormales != null)
        {
            foreach (Light luz in lucesNormales)
            {
                if (luz != null) luz.enabled = false;
            }
        }
        if (lamparasNormales != null && materialApagado != null)
        {
            foreach (Renderer lampara in lamparasNormales)
            {
                if (lampara != null) lampara.sharedMaterial = materialApagado;
            }
        }

        foreach (Light luz in luces)
        {
            luz.enabled = true;
        }
    }

    void Update()
    {
        if (!activas)
        {
            return;
        }

        float latido = Mathf.PingPong(Time.time * velocidad, 1f);
        foreach (Light luz in luces)
        {
            luz.intensity = Mathf.Lerp(intensidadMinima, intensidadMaxima, latido);
        }
    }
}
