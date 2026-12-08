using UnityEngine;

// Extintor colocado en el edificio que el jugador puede recoger o recargar con E.
public class ExtintorRecogible : MonoBehaviour, IInteractuable
{
    bool recogido;

    public string TextoAccion => "[E] Recoger extintor";
    public bool PuedeInteractuar => !recogido;

    public void Interactuar(GameObject jugador)
    {
        if (recogido || jugador == null)
        {
            return;
        }

        ExtintorJugador extintorJugador = jugador.GetComponentInChildren<ExtintorJugador>();
        if (extintorJugador == null)
        {
            return;
        }

        recogido = true;
        extintorJugador.Recoger();
        gameObject.SetActive(false);

        if (GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.MostrarAviso("Extintor equipado. Mantené clic izquierdo para apagar fuegos pequeños.");
        }
    }
}
