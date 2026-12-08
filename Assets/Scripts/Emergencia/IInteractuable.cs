using UnityEngine;

// Contrato común para todos los objetos con los que el jugador interactúa usando la tecla E.
public interface IInteractuable
{
    string TextoAccion { get; }
    bool PuedeInteractuar { get; }
    void Interactuar(GameObject jugador);
}
