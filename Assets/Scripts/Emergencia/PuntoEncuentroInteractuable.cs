using UnityEngine;

// Tótem en el Punto de Encuentro (patio) que permite finalizar el simulacro con E.
public class PuntoEncuentroInteractuable : MonoBehaviour, IInteractuable
{
    public string TextoAccion => "[E] Finalizar evacuación y ver resultados";

    public bool PuedeInteractuar => GestorEmergencia.Instancia != null
        && GestorEmergencia.Instancia.AlarmaActiva
        && GestorSimulacro.Instancia != null
        && !GestorSimulacro.Instancia.Terminado;

    public void Interactuar(GameObject jugador)
    {
        if (PuedeInteractuar)
        {
            GestorSimulacro.Instancia.FinalizarPorJugadorEnPatio();
        }
    }
}
