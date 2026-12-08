using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Un foco de fuego. Está apagado hasta que empieza la emergencia.
// Encendido, quema al jugador que entra en su zona, puede crecer con el tiempo
// y, mientras sea chico, se apaga con el extintor. Los grandes no se apagan.
public class Fuego : MonoBehaviour
{
    public static readonly List<Fuego> Todos = new List<Fuego>();

    [Header("Partes del fuego")]
    [SerializeField] ParticleSystem llamas;
    [SerializeField] ParticleSystem humo;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;

    [Header("Luz")]
    [SerializeField] float intensidadLuz = 3f;
    [SerializeField] float velocidadParpadeo = 8f;

    [Header("Simulacro")]
    [SerializeField] bool encenderConIncendio;          // se enciende solo cuando el GestorEmergencia inicia el incendio
    [SerializeField] bool esGrande;                     // grande desde el principio: no se puede apagar
    [SerializeField] float escalaInicial = 1f;
    [SerializeField] float escalaMaxima = 1f;
    [SerializeField] float crecimientoPorSegundo = 0f;
    [SerializeField] float escalaGrande = 1.5f;         // al llegar a este tamaño ya no se puede apagar
    [SerializeField] float segundosParaApagar = 3f;     // segundos de extintor para un fuego de escala 1
    [SerializeField] float escalaApagado = 0.3f;

    bool encendido;
    bool apagado;
    float escala;
    float escalaAplicada;
    Vector3 escalaBase;
    NavMeshObstacle obstaculo;
    SaludJugador jugadorDentro;   // el jugador, mientras esté dentro de la zona del fuego

    public bool Encendido => encendido;
    public bool Apagado => apagado;
    public bool EsGrande => esGrande || escala >= escalaGrande;

    void Awake()
    {
        if (luz != null)
        {
            luz.enabled = false;
        }
        escalaBase = transform.localScale;
        escala = escalaInicial;
        AplicarEscala();

        // El obstáculo solo talla el NavMesh cuando el fuego está encendido.
        obstaculo = GetComponent<NavMeshObstacle>();
        if (obstaculo != null)
        {
            obstaculo.carveOnlyStationary = false;
            obstaculo.enabled = false;
        }

        // Las partículas crecen junto con el objeto.
        UsarEscalaDeJerarquia(llamas);
        UsarEscalaDeJerarquia(humo);
    }

    void OnEnable()
    {
        Todos.Add(this);
    }

    void OnDisable()
    {
        Todos.Remove(this);
    }

    void Start()
    {
        if (encenderConIncendio && GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += Encender;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio -= Encender;
        }
    }

    // La llama el evento "Al Iniciar Emergencia" del GestorEmergencia o la PropagacionFuego.
    public void Encender()
    {
        if (encendido || apagado)
        {
            return;
        }
        encendido = true;
        if (llamas != null) llamas.Play();
        if (humo != null) humo.Play();
        if (luz != null) luz.enabled = true;
        if (sonido != null) sonido.Play();
        if (obstaculo != null) obstaculo.enabled = true;
    }

    void Update()
    {
        if (!encendido)
        {
            return;
        }

        // Crece poco a poco hasta su tamaño máximo.
        if (crecimientoPorSegundo > 0f && escala < escalaMaxima)
        {
            escala = Mathf.MoveTowards(escala, escalaMaxima, crecimientoPorSegundo * Time.deltaTime);
            if (Mathf.Abs(escala - escalaAplicada) > 0.04f)
            {
                AplicarEscala();
            }
        }

        // PerlinNoise da números entre 0 y 1 que cambian suave: la luz titila como una llama.
        if (luz != null)
        {
            float ruido = Mathf.PerlinNoise(Time.time * velocidadParpadeo, 0f);
            luz.intensity = intensidadLuz * escala * (0.6f + 0.4f * ruido);
        }

        // Mientras el jugador siga dentro, lo mantiene en llamas.
        if (jugadorDentro != null)
        {
            jugadorDentro.Prender();
        }
    }

    // La llama el extintor cada cuadro que lo alcanza. Devuelve false si no le hace efecto.
    public bool Apagar(float segundos)
    {
        if (!encendido || EsGrande)
        {
            return false;
        }
        escala -= segundos / Mathf.Max(0.1f, segundosParaApagar);
        AplicarEscala();
        if (escala <= escalaApagado)
        {
            Extinguir();
        }
        return true;
    }

    void Extinguir()
    {
        encendido = false;
        apagado = true;
        jugadorDentro = null;
        if (llamas != null) llamas.Stop();
        if (humo != null) humo.Stop();
        if (luz != null) luz.enabled = false;
        if (sonido != null) sonido.Stop();
        if (obstaculo != null) obstaculo.enabled = false;
    }

    void AplicarEscala()
    {
        transform.localScale = escalaBase * Mathf.Max(0.05f, escala);
        escalaAplicada = escala;
    }

    static void UsarEscalaDeJerarquia(ParticleSystem sistema)
    {
        if (sistema == null)
        {
            return;
        }
        ParticleSystem.MainModule principal = sistema.main;
        principal.scalingMode = ParticleSystemScalingMode.Hierarchy;
    }

    // Unity llama a estas dos funciones cuando algo entra o sale del Box Collider con Is Trigger.
    void OnTriggerEnter(Collider otro)
    {
        SaludJugador salud = otro.GetComponent<SaludJugador>();
        if (salud != null)
        {
            jugadorDentro = salud;
        }
    }

    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponent<SaludJugador>() != null)
        {
            jugadorDentro = null;
        }
    }
}
