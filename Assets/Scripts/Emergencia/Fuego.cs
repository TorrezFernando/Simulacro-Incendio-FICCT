using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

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

    [Header("Humo progresivo del foco")]
    [SerializeField] bool humoProgresivo = true;
    [SerializeField] float segundosCrecimientoHumo = 90f;
    [SerializeField] float tasaHumoInicial = 4f;
    [SerializeField] float tasaHumoMaxima = 15f;
    [SerializeField] float tamanoHumoInicial = 0.55f;
    [SerializeField] float tamanoHumoMaximo = 1.65f;
    [SerializeField] int maxParticulasHumo = 60;

    bool encendido;
    bool apagado;
    float escala;
    float escalaAplicada;
    float tiempoEncendido;
    Vector3 escalaBase;
    NavMeshObstacle obstaculo;
    SaludJugador jugadorDentro;   // el jugador, mientras esté dentro de la zona del fuego

    public bool Encendido => encendido;
    public bool Apagado => apagado;
    public bool EsGrande => esGrande || escala >= escalaGrande;
    public float Edad => tiempoEncendido;
    public ParticleSystem SistemaHumo => humo;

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

        // Las llamas crecen junto con el objeto; el humo progresivo ajusta su tamaño con la edad del fuego.
        UsarEscalaDeJerarquia(llamas);
        if (humoProgresivo)
        {
            ConfigurarHumoProgresivo();
        }
        else
        {
            UsarEscalaDeJerarquia(humo);
        }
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
        tiempoEncendido = 0f;
        if (humoProgresivo && humo != null)
        {
            if (GestorHumo.Instancia != null && GestorHumo.Instancia.MaterialHumo != null)
            {
                AplicarMaterialHumo(GestorHumo.Instancia.MaterialHumo);
            }
            ActualizarHumoProgresivo();
        }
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

        tiempoEncendido += Time.deltaTime;
        if (humoProgresivo && humo != null)
        {
            ActualizarHumoProgresivo();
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

    public void AplicarMaterialHumo(Material mat)
    {
        if (humo == null || mat == null)
        {
            return;
        }
        ParticleSystemRenderer renderer = humo.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 0.8f;
        }
    }

    void ConfigurarHumoProgresivo()
    {
        if (humo == null)
        {
            return;
        }

        ParticleSystem.MainModule principal = humo.main;
        principal.scalingMode = ParticleSystemScalingMode.Local;
        principal.simulationSpace = ParticleSystemSimulationSpace.World;
        principal.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 3.8f);
        principal.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
        principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        principal.maxParticles = esGrande ? Mathf.RoundToInt(maxParticulasHumo * 1.5f) : maxParticulasHumo;

        ParticleSystem.ShapeModule forma = humo.shape;
        forma.enabled = true;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 26f;
        forma.radius = esGrande ? 0.55f : 0.3f;

        ParticleSystem.SizeOverLifetimeModule tamanoVida = humo.sizeOverLifetime;
        tamanoVida.enabled = true;
        tamanoVida.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.85f));

        ParticleSystem.ColorOverLifetimeModule colorVida = humo.colorOverLifetime;
        colorVida.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.88f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.75f, 0.65f), new GradientAlphaKey(0f, 1f) }
        );
        colorVida.color = grad;

        ParticleSystem.CollisionModule colision = humo.collision;
        colision.enabled = false;
        ParticleSystem.LightsModule luces = humo.lights;
        luces.enabled = false;

        ParticleSystemRenderer renderer = humo.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 0.8f;
        }
    }

    void ActualizarHumoProgresivo()
    {
        float progreso = Mathf.Clamp01(tiempoEncendido / Mathf.Max(1f, segundosCrecimientoHumo));
        float factorTamanoFuego = esGrande ? 1.35f : Mathf.Clamp(escala, 0.7f, 1.3f);
        float factorCalidad = GestorHumo.Instancia != null ? GestorHumo.Instancia.FactorCalidad : 1f;

        ParticleSystem.EmissionModule emision = humo.emission;
        emision.rateOverTime = Mathf.Lerp(tasaHumoInicial, tasaHumoMaxima, progreso) * factorTamanoFuego * factorCalidad;

        ParticleSystem.MainModule principal = humo.main;
        float tamano = Mathf.Lerp(tamanoHumoInicial, tamanoHumoMaximo, progreso) * Mathf.Clamp(escala, 0.75f, 1.35f);
        principal.startSize = new ParticleSystem.MinMaxCurve(tamano * 0.8f, tamano * 1.2f);

        float alfa = Mathf.Lerp(0.24f, 0.56f, progreso);
        Color gris = new Color(0.20f, 0.20f, 0.22f, alfa);
        Color oscuro = new Color(0.11f, 0.11f, 0.13f, alfa);
        principal.startColor = new ParticleSystem.MinMaxGradient(gris, oscuro);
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
