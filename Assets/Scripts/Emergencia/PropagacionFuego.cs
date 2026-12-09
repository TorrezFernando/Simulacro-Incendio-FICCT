using System.Collections;
using UnityEngine;

// Propaga el incendio con el tiempo encendiendo focos nuevos en distintas zonas y pisos.
// Balance final FICCT: intervaloSegundos = 35 (4 focos escalonados a los 35, 70, 105 y 140 s tras iniciar el incendio).
public class PropagacionFuego : MonoBehaviour
{
    [SerializeField] Fuego[] focosSecundarios;
    [SerializeField] float intervaloSegundos = 15f;

    Coroutine rutina;

    void Start()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += IniciarPropagacion;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio -= IniciarPropagacion;
        }
    }

    void IniciarPropagacion()
    {
        if (rutina == null && focosSecundarios != null && focosSecundarios.Length > 0)
        {
            rutina = StartCoroutine(Propagar());
        }
    }

    IEnumerator Propagar()
    {
        for (int i = 0; i < focosSecundarios.Length; i++)
        {
            yield return new WaitForSeconds(intervaloSegundos);

            if (GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado)
            {
                yield break;
            }

            Fuego foco = focosSecundarios[i];
            if (foco != null && !foco.Encendido && !foco.Apagado)
            {
                foco.Encender();
                if (GestorSimulacro.Instancia != null)
                {
                    GestorSimulacro.Instancia.MostrarAviso("¡El incendio se propagó a otra zona del edificio!");
                }
            }
        }
    }
}
