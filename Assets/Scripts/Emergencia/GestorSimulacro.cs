using UnityEngine;
using UnityEngine.InputSystem;

// Coordina las misiones del simulacro FICCT, el conteo de evacuados y la pantalla de resultados.
public class GestorSimulacro : MonoBehaviour
{
    public static GestorSimulacro Instancia { get; private set; }

    [Header("Referencias")]
    [SerializeField] SaludJugador saludJugador;
    [SerializeField] ControladorPrimeraPersona controladorJugador;
    [SerializeField] InteraccionJugador interaccionJugador;
    [SerializeField] ExtintorJugador extintorJugador;
    [SerializeField] PantallaResultados pantallaResultados;

    [Header("Reglas de éxito")]
    [SerializeField] int rescatesRequeridos = 3;

    public bool MisionAlarmaCumplida { get; private set; }
    public bool MisionPuertaCumplida { get; private set; }
    public bool JugadorEnPatio { get; private set; }
    public bool Terminado { get; private set; }

    public int PersonasTotal { get; private set; }
    public int PersonasSalvadas { get; private set; }
    public int PersonasNecesitadasTotal { get; private set; }
    public int PersonasRescatadas { get; private set; }
    public int Puntaje { get; private set; }
    public int PuntajeMaximo { get; private set; }
    public int PersonasSiguiendo { get; private set; }
    public int RescatesRequeridos => rescatesRequeridos;

    public bool MisionRescatesCumplida => PersonasRescatadas >= rescatesRequeridos;
    public bool TodasMisionesPreviasCumplidas => MisionAlarmaCumplida && MisionPuertaCumplida && MisionRescatesCumplida;

    public float TiempoEvacuacion { get; private set; }
    public string AvisoActual => Time.unscaledTime <= finAviso ? textoAviso : string.Empty;

    string textoAviso = string.Empty;
    float finAviso;
    int rescatesNotificados;

    void Awake()
    {
        Instancia = this;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void OnDestroy()
    {
        if (Instancia == this)
        {
            Instancia = null;
        }
        if (saludJugador != null)
        {
            saludJugador.AlMorir -= AlMorirJugador;
        }
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio -= AlIniciarIncendio;
            GestorEmergencia.Instancia.AlSonarAlarma -= AlSonarAlarma;
        }
    }

    void Start()
    {
        if (saludJugador != null)
        {
            saludJugador.AlMorir += AlMorirJugador;
        }
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += AlIniciarIncendio;
            GestorEmergencia.Instancia.AlSonarAlarma += AlSonarAlarma;
        }
        ActualizarConteos();
        MostrarAviso("Recorré la FICCT. Al iniciar el incendio, activá el pulsador de alarma.", 5f);
    }

    void AlIniciarIncendio()
    {
        if (GestorEmergencia.Instancia != null && !GestorEmergencia.Instancia.AlarmaActiva)
        {
            MostrarAviso("¡INCENDIO EN EL LABORATORIO! Activá el pulsador de alarma [E] y cerrá la puerta cortafuego.", 6f);
        }
    }

    void AlSonarAlarma()
    {
        if (GestorEmergencia.Instancia != null && GestorEmergencia.Instancia.AlarmaManual)
        {
            MisionAlarmaCumplida = true;
        }
        else if (!MisionAlarmaCumplida)
        {
            MostrarAviso("La alarma automática se activó. Evacuá el edificio y rescatá a los atrapados.", 5f);
        }
    }

    public void RegistrarAlarmaManual()
    {
        MisionAlarmaCumplida = true;
    }

    public void RegistrarPuertaCerrada()
    {
        MisionPuertaCumplida = true;
    }

    public void NotificarJugadorEnZonaSegura(bool dentro)
    {
        JugadorEnPatio = dentro;
        if (!dentro || Terminado)
        {
            return;
        }

        if (GestorEmergencia.Instancia != null && GestorEmergencia.Instancia.AlarmaActiva)
        {
            ActualizarConteos();
            if (TodasMisionesPreviasCumplidas)
            {
                Finalizar(true, "Completaste todas las misiones y evacuaste al Punto de Encuentro.");
            }
            else
            {
                MostrarAviso("Llegaste al patio. Podés volver por las misiones pendientes o pulsar [F] para finalizar.", 6f);
            }
        }
    }

    public void FinalizarPorJugadorEnPatio()
    {
        if (Terminado)
        {
            return;
        }
        ActualizarConteos();
        bool exito = TodasMisionesPreviasCumplidas;
        string motivo = exito
            ? "Completaste todas las misiones y evacuaste al Punto de Encuentro."
            : "Evacuaste al patio, pero quedaron misiones obligatorias sin completar.";
        Finalizar(exito, motivo);
    }

    public void MostrarAviso(string mensaje, float duracion = 4.5f)
    {
        textoAviso = mensaje;
        finAviso = Time.unscaledTime + duracion;
    }

    void Update()
    {
        if (Terminado || MenuPausa.EstaPausado)
        {
            return;
        }

        if (GestorEmergencia.Instancia != null && GestorEmergencia.Instancia.AlarmaActiva)
        {
            TiempoEvacuacion = Mathf.Max(0f, Time.time - GestorEmergencia.Instancia.TiempoAlarma);
        }

        ActualizarConteos();

        if (PersonasRescatadas > rescatesNotificados)
        {
            rescatesNotificados = PersonasRescatadas;
            MostrarAviso($"Persona guiada a salvo ({PersonasRescatadas}/{rescatesRequeridos}). Puntaje: {Puntaje} pts", 4f);
        }

        // Si el jugador espera en el patio mientras los guiados entran, gana al completarse el requisito.
        if (JugadorEnPatio && GestorEmergencia.Instancia != null && GestorEmergencia.Instancia.AlarmaActiva)
        {
            if (TodasMisionesPreviasCumplidas)
            {
                Finalizar(true, "Completaste todas las misiones y evacuaste al Punto de Encuentro.");
                return;
            }

            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                FinalizarPorJugadorEnPatio();
            }
        }
    }

    void ActualizarConteos()
    {
        int total = 0;
        int salvadas = 0;
        int necesitadas = 0;
        int rescatadas = 0;
        int siguiendo = 0;
        int puntaje = 0;
        int puntajeMax = 0;

        for (int i = 0; i < PersonaEvacuando.Todas.Count; i++)
        {
            PersonaEvacuando p = PersonaEvacuando.Todas[i];
            if (p == null)
            {
                continue;
            }
            total++;
            if (p.ASalvo)
            {
                salvadas++;
            }
            if (p.NecesitaAyuda)
            {
                necesitadas++;
                PersonaRescatable resc = p.GetComponent<PersonaRescatable>();
                int pts = resc != null ? resc.Puntos : 5;
                puntajeMax += pts;
                if (p.ASalvo)
                {
                    rescatadas++;
                    puntaje += pts;
                }
                else if (p.EstadoActual == PersonaEvacuando.Estado.Siguiendo)
                {
                    siguiendo++;
                }
            }
        }

        PersonasTotal = total;
        PersonasSalvadas = salvadas;
        PersonasNecesitadasTotal = necesitadas;
        PersonasRescatadas = rescatadas;
        PersonasSiguiendo = siguiendo;
        Puntaje = puntaje;
        PuntajeMaximo = puntajeMax;
    }

    void AlMorirJugador()
    {
        Finalizar(false, "Perdiste toda tu vida por exposición al fuego o al humo.");
    }

    void Finalizar(bool exito, string motivo)
    {
        if (Terminado)
        {
            return;
        }
        Terminado = true;
        ActualizarConteos();

        if (controladorJugador != null) controladorJugador.enabled = false;
        if (interaccionJugador != null) interaccionJugador.enabled = false;
        if (extintorJugador != null) extintorJugador.enabled = false;

        if (MenuPausa.Instancia != null)
        {
            MenuPausa.Instancia.CerrarPorFinSimulacro();
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioListener.pause = false;
        Time.timeScale = 0f;

        if (pantallaResultados != null)
        {
            pantallaResultados.Mostrar(
                exito,
                motivo,
                TiempoEvacuacion,
                PersonasSalvadas,
                PersonasTotal,
                PersonasRescatadas,
                PersonasNecesitadasTotal,
                MisionAlarmaCumplida,
                MisionPuertaCumplida,
                MisionRescatesCumplida,
                JugadorEnPatio && (saludJugador == null || !saludJugador.Derrotado),
                Puntaje,
                PuntajeMaximo
            );
        }
    }
}
