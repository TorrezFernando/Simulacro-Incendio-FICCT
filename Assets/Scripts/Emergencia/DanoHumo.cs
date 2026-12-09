using UnityEngine;

// Aplica daño por inhalación de humo dentro del edificio cuando el incendio está activo.
// El jugador pierde vida mucho más rápido de pie que agachado.
// Cerrar una puerta cortafuego reduce la intensidad del humo.
// Balance final FICCT:
//   segundosHastaHumoDenso = 60 s (el humo denso no cubre el punto de inicio en los primeros 60 s),
//   segundosRampaHumo = 45 s (subida gradual de densidad),
//   danoDePiePorSegundo = 1.15, danoAgachadoPorSegundo = 0.30 (proporción ~3.83:1, igual que 4.2/1.1),
//   factorPuertaCerrada = 0.55.
//   Resultado: quieto al inicio (de pie, sin cerrar puerta) muere a ~116 s tras alarma automática (~160 s si alarma manual);
//   moviéndose normal (puerta cerrada o agachado a ratos) tiene ~3 a 3.8 min de margen.
public class DanoHumo : MonoBehaviour
{
    [SerializeField] SaludJugador salud;
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Bounds zonaInterior = new Bounds(new Vector3(0f, 7f, 0f), new Vector3(38f, 16f, 21f));
    [SerializeField] float segundosHastaHumoDenso = 60f;
    [SerializeField] float segundosRampaHumo = 45f;
    [SerializeField] float danoDePiePorSegundo = 1.15f;
    [SerializeField] float danoAgachadoPorSegundo = 0.30f;
    [SerializeField] float factorPuertaCerrada = 0.55f;

    float tiempoInicioIncendio = -1f;

    public bool EnHumo { get; private set; }
    public float NivelHumo { get; private set; }

    void Start()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += AlIniciarIncendio;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio -= AlIniciarIncendio;
        }
    }

    void AlIniciarIncendio()
    {
        tiempoInicioIncendio = Time.time;
    }

    void Update()
    {
        EnHumo = false;
        NivelHumo = 0f;

        if (salud == null || salud.Derrotado || controlador == null)
        {
            return;
        }
        if (GestorEmergencia.Instancia == null || !GestorEmergencia.Instancia.IncendioActivo)
        {
            return;
        }
        if (GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado)
        {
            return;
        }
        if (ZonaSegura.Contiene(transform.position) || !zonaInterior.Contains(transform.position))
        {
            return;
        }

        if (tiempoInicioIncendio < 0f)
        {
            tiempoInicioIncendio = Time.time;
        }

        float transcurrido = Time.time - tiempoInicioIncendio;
        if (transcurrido < segundosHastaHumoDenso)
        {
            return;
        }

        NivelHumo = Mathf.Clamp01((transcurrido - segundosHastaHumoDenso) / Mathf.Max(1f, segundosRampaHumo));
        // Coincide con la intensidad visible del humo en el piso del jugador sin superar nunca las tasas originales.
        if (GestorHumo.Instancia != null)
        {
            NivelHumo = Mathf.Min(NivelHumo, GestorHumo.Instancia.ObtenerIntensidadEnPosicion(transform.position));
        }
        if (NivelHumo <= 0.05f)
        {
            return;
        }

        EnHumo = true;
        float danoBase = controlador.Agachado ? danoAgachadoPorSegundo : danoDePiePorSegundo;
        float factorPuerta = PuertaCortafuego.PuertasCerradasActivas > 0 ? factorPuertaCerrada : 1f;
        float danoCuadro = danoBase * (0.4f + 0.6f * NivelHumo) * factorPuerta * Time.deltaTime;
        salud.RecibirDano(danoCuadro);
    }
}
