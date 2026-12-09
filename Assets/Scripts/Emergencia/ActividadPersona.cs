using UnityEngine;
using UnityEngine.AI;

// Actividad normal de las personas antes de que suene la alarma:
// caminan entre aula y pasillo haciendo pausas breves.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(PersonaEvacuando))]
public class ActividadPersona : MonoBehaviour
{
    [SerializeField] Transform[] puntosActividad;
    [SerializeField] float velocidadNormal = 1.6f;
    [SerializeField] float pausaMinima = 1.5f;
    [SerializeField] float pausaMaxima = 4f;

    NavMeshAgent agente;
    PersonaEvacuando persona;
    float velocidadEvacuacion;
    int indiceActual;
    float tiempoSiguienteDestino;
    bool esperando;
    bool restaurado;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        persona = GetComponent<PersonaEvacuando>();
        velocidadEvacuacion = agente.speed;
    }

    void Start()
    {
        if (persona != null)
        {
            persona.AsegurarAgenteEnNavMesh();
        }
        if (puntosActividad != null && puntosActividad.Length > 0)
        {
            agente.speed = velocidadNormal;
            indiceActual = Random.Range(0, puntosActividad.Length);
            esperando = true;
            tiempoSiguienteDestino = Time.time + Random.Range(0.2f, pausaMinima);
        }
    }

    void Update()
    {
        if (persona.EstadoActual != PersonaEvacuando.Estado.Actividad)
        {
            if (!restaurado)
            {
                restaurado = true;
                if (persona.EstadoActual == PersonaEvacuando.Estado.Evacuando)
                {
                    agente.speed = velocidadEvacuacion;
                }
            }
            return;
        }

        if (puntosActividad == null || puntosActividad.Length == 0 || !agente.enabled || !agente.isOnNavMesh)
        {
            return;
        }

        if (esperando)
        {
            if (Time.time >= tiempoSiguienteDestino)
            {
                esperando = false;
                Transform destino = puntosActividad[indiceActual];
                if (destino != null)
                {
                    agente.SetDestination(destino.position);
                }
            }
            return;
        }

        if (!agente.pathPending && agente.remainingDistance <= agente.stoppingDistance + 0.35f)
        {
            esperando = true;
            indiceActual = (indiceActual + 1) % puntosActividad.Length;
            tiempoSiguienteDestino = Time.time + Random.Range(pausaMinima, pausaMaxima);
        }
    }
}
