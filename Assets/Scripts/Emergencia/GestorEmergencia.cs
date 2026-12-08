using UnityEngine;
using UnityEngine.Events;

// Controla las fases de la emergencia: clase normal -> incendio -> alarma (evacuación).
// En la escena de clase incendio y alarma ocurren juntos (alarmaPorPulsador = false).
// En FICCT primero empieza el incendio y la alarma la activa el jugador con el pulsador
// o suena sola después de segundosAlarmaAutomatica.
public class GestorEmergencia : MonoBehaviour
{
    public static GestorEmergencia Instancia { get; private set; }

    [SerializeField] float segundosAntesDeEmpezar = 5f;
    [SerializeField] UnityEvent alIniciarEmergencia;

    [Header("Simulacro FICCT")]
    [SerializeField] bool alarmaPorPulsador;
    [SerializeField] float segundosAlarmaAutomatica = 45f;
    [SerializeField] AudioSource sirena;

    public event System.Action AlIniciarIncendio;
    public event System.Action AlSonarAlarma;

    public bool IncendioActivo { get; private set; }
    public bool AlarmaActiva { get; private set; }
    public bool AlarmaManual { get; private set; }      // true si la activó el jugador con el pulsador
    public float TiempoAlarma { get; private set; }     // Time.time en que sonó la alarma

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
    }

    void Start()
    {
        if (alarmaPorPulsador)
        {
            Invoke(nameof(IniciarIncendio), segundosAntesDeEmpezar);
        }
        else
        {
            Invoke(nameof(IniciarEmergencia), segundosAntesDeEmpezar);
        }
    }

    // Empieza el fuego (todavía sin alarma).
    public void IniciarIncendio()
    {
        if (IncendioActivo)
        {
            return;
        }
        IncendioActivo = true;
        Debug.Log("¡Empezó el incendio!");
        AlIniciarIncendio?.Invoke();

        if (alarmaPorPulsador && !AlarmaActiva)
        {
            Invoke(nameof(AlarmaAutomatica), segundosAlarmaAutomatica);
        }
    }

    void AlarmaAutomatica()
    {
        SonarAlarma(false);
    }

    // Suena la alarma: todos evacúan. manual = la activó el jugador.
    public void SonarAlarma(bool manual)
    {
        if (AlarmaActiva)
        {
            return;
        }
        AlarmaActiva = true;
        AlarmaManual = manual;
        TiempoAlarma = Time.time;
        IniciarIncendio();
        CancelInvoke(nameof(AlarmaAutomatica));
        CancelInvoke(nameof(IniciarIncendio));

        if (sirena != null)
        {
            sirena.Play();
        }
        Debug.Log("!Empezo la emergencia!");
        alIniciarEmergencia?.Invoke();
        AlSonarAlarma?.Invoke();
    }

    // Compatibilidad con la escena de clase: incendio y alarma a la vez.
    public void IniciarEmergencia()
    {
        SonarAlarma(false);
    }
}
