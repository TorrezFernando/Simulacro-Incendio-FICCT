using UnityEngine;

// Niebla gris que se va espesando: simula el humo que llena el ambiente.
public class HumoAmbiente : MonoBehaviour
{
    [SerializeField] Color colorHumo = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] float densidadMaxima = 0.06f;
    [SerializeField] float segundosHastaMaximo = 30;

    [Header("Simulacro FICCT")]
    [SerializeField] bool escucharGestor;   // se activa sola cuando empieza el incendio

    bool activo;

    void Start()
    {
        if (escucharGestor && GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += Activar;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio -= Activar;
        }
    }

    public void Activar()
    {
        if (activo)
        {
            return;
        }
        activo = true;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorHumo;
        RenderSettings.fogDensity = 0f;
    }

    void Update()
    {
        if (!activo)
        {
            return;
        }

        float paso = densidadMaxima / segundosHastaMaximo * Time.deltaTime;
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, densidadMaxima, paso);
    }
}
