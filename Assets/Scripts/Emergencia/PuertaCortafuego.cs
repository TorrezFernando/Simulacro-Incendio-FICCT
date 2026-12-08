using UnityEngine;
using UnityEngine.AI;

// Puerta cortafuego interactuable con E: cerrarla frena el avance del humo y talla el NavMesh.
public class PuertaCortafuego : MonoBehaviour, IInteractuable
{
    public static int PuertasCerradasActivas { get; private set; }

    [SerializeField] Transform pivoteHoja;
    [SerializeField] NavMeshObstacle obstaculoNavMesh;
    [SerializeField] float anguloAbierta = 90f;
    [SerializeField] float anguloCerrada = 0f;
    [SerializeField] float velocidadGiro = 220f;
    [SerializeField] bool abierta = true;

    float anguloActual;
    bool contabilizadaCerrada;

    public bool EstaCerrada => !abierta;
    public string TextoAccion => abierta
        ? "[E] Cerrar puerta cortafuego (frena el humo)"
        : "[E] Abrir puerta cortafuego";

    public bool PuedeInteractuar => true;

    void Awake()
    {
        anguloActual = abierta ? anguloAbierta : anguloCerrada;
        AplicarRotacion();
        if (obstaculoNavMesh != null)
        {
            obstaculoNavMesh.carving = true;
            obstaculoNavMesh.carveOnlyStationary = false;
            obstaculoNavMesh.enabled = !abierta;
        }
    }

    void OnEnable()
    {
        ActualizarContador(!abierta);
    }

    void OnDisable()
    {
        ActualizarContador(false);
    }

    void Update()
    {
        float objetivo = abierta ? anguloAbierta : anguloCerrada;
        if (!Mathf.Approximately(anguloActual, objetivo))
        {
            anguloActual = Mathf.MoveTowards(anguloActual, objetivo, velocidadGiro * Time.deltaTime);
            AplicarRotacion();
        }
    }

    public void Interactuar(GameObject jugador)
    {
        abierta = !abierta;
        if (obstaculoNavMesh != null)
        {
            obstaculoNavMesh.enabled = !abierta;
        }

        ActualizarContador(!abierta);

        if (!abierta && GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.RegistrarPuertaCerrada();
            GestorSimulacro.Instancia.MostrarAviso("Puerta cortafuego cerrada: el humo avanza más lento.");
        }
        else if (abierta && GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.MostrarAviso("Puerta cortafuego abierta.");
        }
    }

    void AplicarRotacion()
    {
        if (pivoteHoja != null)
        {
            pivoteHoja.localRotation = Quaternion.Euler(0f, anguloActual, 0f);
        }
    }

    void ActualizarContador(bool cerrada)
    {
        if (cerrada && !contabilizadaCerrada)
        {
            contabilizadaCerrada = true;
            PuertasCerradasActivas++;
        }
        else if (!cerrada && contabilizadaCerrada)
        {
            contabilizadaCerrada = false;
            PuertasCerradasActivas = Mathf.Max(0, PuertasCerradasActivas - 1);
        }
    }
}
