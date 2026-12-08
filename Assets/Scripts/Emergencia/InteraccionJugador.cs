using UnityEngine;
using UnityEngine.InputSystem;

// Detecta objetos IInteractuable frente a la cámara del jugador y ejecuta su acción con E.
public class InteraccionJugador : MonoBehaviour
{
    [SerializeField] Transform camara;
    [SerializeField] float distanciaMaxima = 3.4f;
    [SerializeField] float radioAsistencia = 0.14f;
    [SerializeField] LayerMask capas = ~0;

    IInteractuable objetivoActual;

    public string AvisoActual => objetivoActual != null && objetivoActual.PuedeInteractuar
        ? objetivoActual.TextoAccion
        : string.Empty;

    void Update()
    {
        objetivoActual = BuscarInteractuable();

        if (objetivoActual != null && objetivoActual.PuedeInteractuar
            && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            objetivoActual.Interactuar(gameObject);
        }
    }

    IInteractuable BuscarInteractuable()
    {
        if (camara == null)
        {
            return null;
        }

        Ray rayo = new Ray(camara.position, camara.forward);
        if (Physics.Raycast(rayo, out RaycastHit impacto, distanciaMaxima, capas, QueryTriggerInteraction.Collide))
        {
            IInteractuable hallado = ExtraerInteractuable(impacto.collider);
            if (hallado != null)
            {
                return hallado;
            }
        }

        if (Physics.SphereCast(rayo, radioAsistencia, out RaycastHit impactoEsfera, distanciaMaxima, capas, QueryTriggerInteraction.Collide))
        {
            return ExtraerInteractuable(impactoEsfera.collider);
        }

        return null;
    }

    IInteractuable ExtraerInteractuable(Collider col)
    {
        if (col == null || col.transform.IsChildOf(transform) || col.transform == transform)
        {
            return null;
        }
        IInteractuable interactuable = col.GetComponentInParent<IInteractuable>();
        return interactuable != null && interactuable.PuedeInteractuar ? interactuable : null;
    }
}
