using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Persona con NavMeshAgent. Antes de la alarma hace su actividad (ActividadPersona);
// con la alarma evacúa al punto de encuentro, opcionalmente pasando por un punto intermedio
// (ruta variada). Si necesita ayuda (herida, atrapada o desorientada) se queda quieta
// hasta que el jugador la guía; entonces lo sigue hasta el patio.
public class PersonaEvacuando : MonoBehaviour
{
    public enum Estado { Actividad, Evacuando, EsperandoAyuda, Siguiendo, ASalvo }

    public static readonly List<PersonaEvacuando> Todas = new List<PersonaEvacuando>();

    [SerializeField] Transform puntoEncuentro;
    [SerializeField] Transform cuerpo;
    [SerializeField] float alturaRebote = 0.12f;
    [SerializeField] float pasosPorSegundo = 3f;

    [Header("Simulacro")]
    [SerializeField] Transform puntoIntermedio;          // opcional: otra salida o la otra escalera
    [SerializeField] bool necesitaAyuda;
    [SerializeField] float retrasoReaccion = 1f;         // segundos que tarda en reaccionar a la alarma
    [SerializeField] float velocidadSiguiendo = 3f;
    [SerializeField] float distanciaAlLider = 1.8f;

    NavMeshAgent agente;
    Vector3 positionCuerpo;
    Estado estado = Estado.Actividad;
    Transform lider;
    bool pasoPorIntermedio;
    float proximoRecalculo;

    public Estado EstadoActual => estado;
    public bool NecesitaAyuda => necesitaAyuda;
    public bool ASalvo => estado == Estado.ASalvo;
    public bool SiguiendoA(Transform t) => estado == Estado.Siguiendo && lider == t;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        positionCuerpo = cuerpo.localPosition;
    }

    void OnEnable()
    {
        Todas.Add(this);
    }

    void OnDisable()
    {
        Todas.Remove(this);
    }

    void Start()
    {
        AsegurarAgenteEnNavMesh();
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma += AlSonarAlarma;
        }
    }

    // Defensa ante el orden de carga del NavMesh en builds: habilita y posiciona el agente sobre el NavMesh.
    public bool AsegurarAgenteEnNavMesh()
    {
        if (agente == null)
        {
            agente = GetComponent<NavMeshAgent>();
        }
        if (agente == null)
        {
            return false;
        }
        if (!agente.enabled)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hitInicial, 3f, NavMesh.AllAreas))
            {
                transform.position = hitInicial.position;
            }
            agente.enabled = true;
        }
        if (!agente.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agente.Warp(hit.position);
            }
            if (!agente.isOnNavMesh)
            {
                agente.enabled = false;
                agente.enabled = true;
            }
        }
        return agente.isOnNavMesh;
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma -= AlSonarAlarma;
        }
    }

    void AlSonarAlarma()
    {
        Invoke(nameof(Evacuar), retrasoReaccion);
    }

    public void Evacuar()
    {
        if (estado != Estado.Actividad && estado != Estado.Evacuando)
        {
            return;
        }
        if (necesitaAyuda)
        {
            estado = Estado.EsperandoAyuda;
            if (agente.enabled && agente.isOnNavMesh) agente.ResetPath();
            return;
        }
        estado = Estado.Evacuando;
        pasoPorIntermedio = puntoIntermedio == null;
        IrAlDestino();
    }

    // El jugador la guía: lo sigue hasta llegar a la zona segura.
    public void Seguir(Transform jugador)
    {
        lider = jugador;
        estado = Estado.Siguiendo;
        agente.speed = velocidadSiguiendo;
        agente.stoppingDistance = distanciaAlLider;
        proximoRecalculo = 0f;
    }

    // Lo llama RutaBloqueada cuando cambia el NavMesh.
    public void Recalcular()
    {
        if (estado == Estado.Evacuando)
        {
            IrAlDestino();
        }
    }

    void IrAlDestino()
    {
        if (!agente.enabled || !agente.isOnNavMesh)
        {
            return;
        }
        Transform destino = pasoPorIntermedio ? puntoEncuentro : puntoIntermedio;
        if (destino != null)
        {
            agente.SetDestination(destino.position);
        }
    }

    void Update()
    {
        Rebotar();

        switch (estado)
        {
            case Estado.Evacuando:
                ActualizarEvacuacion();
                break;
            case Estado.Siguiendo:
                if (lider != null && agente.enabled && agente.isOnNavMesh && Time.time >= proximoRecalculo)
                {
                    proximoRecalculo = Time.time + 0.3f;
                    agente.SetDestination(lider.position);
                }
                break;
        }

        if ((estado == Estado.Evacuando || estado == Estado.Siguiendo) && ZonaSegura.Contiene(transform.position))
        {
            LlegarASalvo();
        }
    }

    void ActualizarEvacuacion()
    {
        if (!agente.enabled || !agente.isOnNavMesh)
        {
            return;
        }

        if (!pasoPorIntermedio && puntoIntermedio != null)
        {
            bool llego = Vector3.Distance(transform.position, puntoIntermedio.position) < 2f;
            bool sinCamino = !agente.pathPending && agente.pathStatus != NavMeshPathStatus.PathComplete;
            if (llego || sinCamino)
            {
                pasoPorIntermedio = true;
                IrAlDestino();
            }
        }

        // Cada tanto revisa que el camino siga siendo válido (por ejemplo, tras un derrumbe).
        if (Time.time >= proximoRecalculo)
        {
            proximoRecalculo = Time.time + 2f;
            if (agente.isOnNavMesh && (agente.isPathStale || agente.pathStatus == NavMeshPathStatus.PathInvalid))
            {
                IrAlDestino();
            }
        }
    }

    void LlegarASalvo()
    {
        estado = Estado.ASalvo;
        lider = null;
        agente.stoppingDistance = 0.5f;
        if (agente.enabled && agente.isOnNavMesh && puntoEncuentro != null)
        {
            agente.SetDestination(puntoEncuentro.position);
        }
    }

    void Rebotar()
    {
        float rapidez = agente != null && agente.enabled && agente.isOnNavMesh && agente.speed > 0f
            ? agente.velocity.magnitude / agente.speed
            : 0f;
        float rebote = Mathf.Abs(Mathf.Sin(Time.time * pasosPorSegundo * Mathf.PI)) * alturaRebote * rapidez;
        cuerpo.localPosition = positionCuerpo + Vector3.up * rebote;
    }
}
