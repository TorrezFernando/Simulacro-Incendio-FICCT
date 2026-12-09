using System;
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
        if (MenuPausa.EstaPausado || Time.timeScale <= 0f)
        {
            return;
        }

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
        IInteractuable directo = BuscarEnImpactos(
            Physics.RaycastAll(rayo, distanciaMaxima, capas, QueryTriggerInteraction.Collide));
        if (directo != null)
        {
            return directo;
        }

        return BuscarEnImpactos(
            Physics.SphereCastAll(rayo, radioAsistencia, distanciaMaxima, capas, QueryTriggerInteraction.Collide));
    }

    IInteractuable BuscarEnImpactos(RaycastHit[] impactos)
    {
        if (impactos == null || impactos.Length == 0)
        {
            return null;
        }

        Array.Sort(impactos, CompararDistancia);

        for (int i = 0; i < impactos.Length; i++)
        {
            Collider col = impactos[i].collider;
            if (col == null || col.transform.IsChildOf(transform) || col.transform == transform)
            {
                continue;
            }

            IInteractuable hallado = ExtraerInteractuable(col);
            if (hallado != null)
            {
                return hallado;
            }

            // Ignora triggers sin interacción (sensores de puertas, zonas, fuego); bloquea con geometría sólida.
            if (!col.isTrigger)
            {
                return null;
            }
        }

        return null;
    }

    static int CompararDistancia(RaycastHit a, RaycastHit b)
    {
        return a.distance.CompareTo(b.distance);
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
