using UnityEngine;

// Red de seguridad: si el jugador cae o sale del escenario, vuelve a la última posición segura
// (pies sobre el suelo y dentro de los límites). Si todavía no hay una, vuelve al punto de inicio.
// Caer por un hueco del piso que se hunde deja al jugador dentro de los límites: ahí no hace nada.
public class LimiteEscenario : MonoBehaviour
{
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Bounds limites = new Bounds(new Vector3(9f, 5f, 3f), new Vector3(30f, 20f, 20f));
    [SerializeField] float segundosEntreGuardados = 1f;

    Vector3 puntoInicio;
    Vector3 ultimaPosicionSegura;
    CharacterController cc;
    float proximoGuardado;

    void Start()
    {
        puntoInicio = transform.position;
        ultimaPosicionSegura = puntoInicio;
        cc = GetComponent<CharacterController>();
    }

    void Update()
    {
        if (!limites.Contains(transform.position))
        {
            controlador.Teletransportar(ultimaPosicionSegura);
            Debug.Log($"El jugador volvió a una posición segura. (t={Time.time:F0}s)");
            return;
        }

        if (Time.time >= proximoGuardado && cc != null && cc.isGrounded)
        {
            proximoGuardado = Time.time + segundosEntreGuardados;
            ultimaPosicionSegura = transform.position + Vector3.up * 0.05f;
        }
    }

    // Dibuja los límites en la vista Scene cuando el objeto está seleccionado.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireCube(limites.center, limites.size);
    }
}
