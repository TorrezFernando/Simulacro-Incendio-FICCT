using UnityEngine;

// Aplica daño por inhalación de humo dentro del edificio cuando el incendio está activo.
// El jugador pierde vida mucho más rápido de pie que agachado.
// Cerrar una puerta cortafuego reduce la intensidad del humo.
public class DanoHumo : MonoBehaviour
{
    [SerializeField] SaludJugador salud;
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Bounds zonaInterior = new Bounds(new Vector3(0f, 7f, 0f), new Vector3(38f, 16f, 21f));
    [SerializeField] float segundosHastaHumoDenso = 6f;
    [SerializeField] float danoDePiePorSegundo = 4.2f;
    [SerializeField] float danoAgachadoPorSegundo = 1.1f;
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

        NivelHumo = Mathf.Clamp01((transcurrido - segundosHastaHumoDenso) / 18f);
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
