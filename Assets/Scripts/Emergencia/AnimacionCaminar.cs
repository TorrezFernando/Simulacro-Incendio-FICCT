using UnityEngine;
using UnityEngine.AI;

// Balancea brazos y piernas en oposición según la velocidad horizontal del NavMeshAgent.
public class AnimacionCaminar : MonoBehaviour
{
    [SerializeField] Transform brazoIzquierdo;
    [SerializeField] Transform brazoDerecho;
    [SerializeField] Transform piernaIzquierda;
    [SerializeField] Transform piernaDerecha;
    [SerializeField] float anguloMaximoPiernas = 30f;
    [SerializeField] float anguloMaximoBrazos = 24f;
    [SerializeField] float frecuenciaBase = 5.5f;
    [SerializeField] float velocidadReferencia = 3.5f;
    [SerializeField] float suavizado = 10f;

    NavMeshAgent agente;
    float fase;
    float amplitudActual;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        // Desfase determinista por instancia para que el grupo no marche sincronizado.
        fase = (Mathf.Abs(GetInstanceID()) % 100) * 0.06283185f;
    }

    void Update()
    {
        float rapidez = 0f;
        if (agente != null && agente.enabled && agente.isOnNavMesh)
        {
            Vector3 velocidad = agente.velocity;
            velocidad.y = 0f;
            rapidez = velocidad.magnitude;
        }

        float objetivoAmplitud = rapidez > 0.08f
            ? Mathf.Clamp01(rapidez / Mathf.Max(0.5f, velocidadReferencia))
            : 0f;

        amplitudActual = Mathf.MoveTowards(amplitudActual, objetivoAmplitud, suavizado * Time.deltaTime);

        if (amplitudActual > 0.001f)
        {
            fase += Time.deltaTime * (frecuenciaBase + rapidez * 2f);
        }

        float seno = Mathf.Sin(fase) * amplitudActual;
        float anguloPierna = seno * anguloMaximoPiernas;
        float anguloBrazo = seno * anguloMaximoBrazos;

        AplicarRotacionX(piernaIzquierda, anguloPierna);
        AplicarRotacionX(piernaDerecha, -anguloPierna);
        AplicarRotacionX(brazoIzquierdo, -anguloBrazo);
        AplicarRotacionX(brazoDerecho, anguloBrazo);
    }

    static void AplicarRotacionX(Transform parte, float angulo)
    {
        if (parte != null)
        {
            parte.localRotation = Quaternion.Euler(angulo, 0f, 0f);
        }
    }
}
