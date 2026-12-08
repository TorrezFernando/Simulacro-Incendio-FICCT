using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Bloquea una salida o pasillo durante la emergencia usando NavMeshObstacle con carving,
// cambia las señales asociadas a estado Bloqueada y fuerza el recálculo de todos los agentes.
public class RutaBloqueada : MonoBehaviour
{
    [SerializeField] float segundosTrasAlarma = 10f;
    [SerializeField] GameObject visualDerrumbe;
    [SerializeField] NavMeshObstacle obstaculoNavMesh;
    [SerializeField] Fuego fuegoBloqueo;
    [SerializeField] SenalSalida[] senalesAfectadas;
    [SerializeField] string avisoJugador = "¡Salida Principal bloqueada por derrumbe! Usá la Salida de Emergencia (Este).";

    bool bloqueada;

    public bool Bloqueada => bloqueada;

    void Awake()
    {
        if (visualDerrumbe != null)
        {
            visualDerrumbe.SetActive(false);
        }
        if (obstaculoNavMesh != null)
        {
            obstaculoNavMesh.carving = true;
            obstaculoNavMesh.carveOnlyStationary = false;
            obstaculoNavMesh.enabled = false;
        }
    }

    void Start()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma += ProgramarBloqueo;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma -= ProgramarBloqueo;
        }
    }

    void ProgramarBloqueo()
    {
        if (!bloqueada)
        {
            StartCoroutine(EjecutarBloqueo());
        }
    }

    IEnumerator EjecutarBloqueo()
    {
        yield return new WaitForSeconds(segundosTrasAlarma);

        if (GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado)
        {
            yield break;
        }

        bloqueada = true;

        if (visualDerrumbe != null)
        {
            visualDerrumbe.SetActive(true);
        }
        if (obstaculoNavMesh != null)
        {
            obstaculoNavMesh.enabled = true;
        }
        if (fuegoBloqueo != null)
        {
            fuegoBloqueo.Encender();
        }
        if (senalesAfectadas != null)
        {
            for (int i = 0; i < senalesAfectadas.Length; i++)
            {
                if (senalesAfectadas[i] != null)
                {
                    senalesAfectadas[i].EstablecerEstado(SenalSalida.Estado.Bloqueada);
                }
            }
        }

        if (GestorSimulacro.Instancia != null && !string.IsNullOrEmpty(avisoJugador))
        {
            GestorSimulacro.Instancia.MostrarAviso(avisoJugador);
        }

        // Espera breve para que Unity aplique el carving al NavMesh antes de recalcular rutas.
        yield return new WaitForSeconds(0.2f);

        for (int i = 0; i < PersonaEvacuando.Todas.Count; i++)
        {
            PersonaEvacuando persona = PersonaEvacuando.Todas[i];
            if (persona != null)
            {
                persona.Recalcular();
            }
        }
    }
}
