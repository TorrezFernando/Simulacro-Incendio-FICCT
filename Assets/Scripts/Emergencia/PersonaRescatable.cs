using UnityEngine;

// Permite que el jugador interactúe con E para guiar a una persona atrapada, herida o desorientada.
[RequireComponent(typeof(PersonaEvacuando))]
public class PersonaRescatable : MonoBehaviour, IInteractuable
{
    [SerializeField] string rolDescripcion = "persona atrapada";
    [SerializeField] Renderer indicadorVisual;
    [SerializeField] int puntos = 5;   // estudiante 5, docente 10, decano 30

    public int Puntos => puntos;
    public string Rol => rolDescripcion;
    [SerializeField] Color colorEsperando = new Color(1f, 0.65f, 0.05f, 1f);
    [SerializeField] Color colorSiguiendo = new Color(0.15f, 0.85f, 1f, 1f);
    [SerializeField] Color colorASalvo = new Color(0.15f, 0.9f, 0.3f, 1f);

    PersonaEvacuando persona;
    MaterialPropertyBlock propiedades;
    PersonaEvacuando.Estado ultimoEstadoVisual;
    bool colorInicializado;

    static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int IdColor = Shader.PropertyToID("_Color");

    public string TextoAccion => $"[E] Guiar a {rolDescripcion} hacia la salida (+{puntos} pts)";

    public bool PuedeInteractuar
    {
        get
        {
            if (persona == null || !persona.NecesitaAyuda)
            {
                return false;
            }
            if (persona.EstadoActual == PersonaEvacuando.Estado.EsperandoAyuda)
            {
                return true;
            }
            // También permite guiarla si el incendio ya empezó aunque el jugador aún no pulsó la alarma.
            return persona.EstadoActual == PersonaEvacuando.Estado.Actividad
                && GestorEmergencia.Instancia != null
                && GestorEmergencia.Instancia.IncendioActivo;
        }
    }

    void Awake()
    {
        persona = GetComponent<PersonaEvacuando>();
        propiedades = new MaterialPropertyBlock();
    }

    void Start()
    {
        ActualizarColor(true);
    }

    void Update()
    {
        ActualizarColor(false);
        if (indicadorVisual != null && persona.EstadoActual == PersonaEvacuando.Estado.EsperandoAyuda)
        {
            // Pequeño pulso vertical para ayudar a localizarla en el humo.
            Vector3 pos = indicadorVisual.transform.localPosition;
            pos.y = 2.15f + Mathf.Sin(Time.time * 4f) * 0.1f;
            indicadorVisual.transform.localPosition = pos;
        }
    }

    public void Interactuar(GameObject jugador)
    {
        if (!PuedeInteractuar || jugador == null)
        {
            return;
        }
        persona.Seguir(jugador.transform);
        ActualizarColor(true);

        if (GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.MostrarAviso($"Te sigue {rolDescripcion}. Llevala hasta el patio.");
        }
    }

    void ActualizarColor(bool forzar)
    {
        if (indicadorVisual == null)
        {
            return;
        }
        if (!forzar && colorInicializado && ultimoEstadoVisual == persona.EstadoActual)
        {
            return;
        }

        colorInicializado = true;
        ultimoEstadoVisual = persona.EstadoActual;

        Color color = colorEsperando;
        if (persona.EstadoActual == PersonaEvacuando.Estado.Siguiendo)
        {
            color = colorSiguiendo;
        }
        else if (persona.EstadoActual == PersonaEvacuando.Estado.ASalvo)
        {
            color = colorASalvo;
        }

        indicadorVisual.GetPropertyBlock(propiedades);
        propiedades.SetColor(IdBaseColor, color);
        propiedades.SetColor(IdColor, color);
        indicadorVisual.SetPropertyBlock(propiedades);
    }
}
