using UnityEngine;

// Niebla gris que se va espesando: simula el humo que llena el ambiente.
// En FICCT se configura con retrasoSegundos = 60, densidadMaxima = 0.04, segundosHastaMaximo = 60
// para que el humo ambiente no cubra el punto de inicio del jugador durante los primeros 60 s.
public class HumoAmbiente : MonoBehaviour
{
    [SerializeField] Color colorHumo = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] float densidadMaxima = 0.06f;
    [SerializeField] float segundosHastaMaximo = 30f;

    [Header("Simulacro FICCT")]
    [SerializeField] bool escucharGestor;      // se activa sola cuando empieza el incendio
    [SerializeField] float retrasoSegundos;    // espera antes de cubrir el edificio con humo ambiente

    bool activo;
    bool nieblaIniciada;
    bool controladoExternamente;
    float tiempoInicioNiebla;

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
        if (activo || controladoExternamente)
        {
            return;
        }
        activo = true;
        tiempoInicioNiebla = Time.time + Mathf.Max(0f, retrasoSegundos);
        if (retrasoSegundos <= 0f)
        {
            IniciarNiebla();
        }
    }

    void IniciarNiebla()
    {
        nieblaIniciada = true;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorHumo;
        RenderSettings.fogDensity = 0f;
    }

    // Permite que GestorHumo sincronice la niebla global con su curva única 0..1.
    public void EstablecerControlExterno(bool externo)
    {
        controladoExternamente = externo;
    }

    public void AplicarIntensidad(float intensidad)
    {
        intensidad = Mathf.Clamp01(intensidad);
        if (intensidad <= 0.001f)
        {
            RenderSettings.fog = false;
            RenderSettings.fogDensity = 0f;
            return;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorHumo;
        RenderSettings.fogDensity = densidadMaxima * intensidad;
    }

    void Update()
    {
        if (controladoExternamente)
        {
            return;
        }
        if (!activo || Time.time < tiempoInicioNiebla)
        {
            return;
        }
        if (!nieblaIniciada)
        {
            IniciarNiebla();
        }

        float paso = densidadMaxima / Mathf.Max(1f, segundosHastaMaximo) * Time.deltaTime;
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, densidadMaxima, paso);
    }
}
