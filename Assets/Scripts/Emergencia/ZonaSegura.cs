using System.Collections.Generic;
using UnityEngine;

// Zona segura (patio / punto de encuentro).
// Registra áreas seguras por BoxCollider para consultarlas desde PersonaEvacuando,
// DanoHumo y GestorSimulacro.
[RequireComponent(typeof(BoxCollider))]
public class ZonaSegura : MonoBehaviour
{
    public static readonly List<ZonaSegura> Todas = new List<ZonaSegura>();

    BoxCollider caja;

    void Awake()
    {
        caja = GetComponent<BoxCollider>();
        caja.isTrigger = true;
    }

    void OnEnable()
    {
        if (!Todas.Contains(this))
        {
            Todas.Add(this);
        }
    }

    void OnDisable()
    {
        Todas.Remove(this);
    }

    // Devuelve true si la posición mundial está dentro de alguna zona segura.
    public static bool Contiene(Vector3 posicion)
    {
        for (int i = 0; i < Todas.Count; i++)
        {
            ZonaSegura zona = Todas[i];
            if (zona != null && zona.ContieneLocal(posicion))
            {
                return true;
            }
        }
        return false;
    }

    bool ContieneLocal(Vector3 posicion)
    {
        if (caja == null)
        {
            return false;
        }
        Vector3 local = transform.InverseTransformPoint(posicion) - caja.center;
        Vector3 mitad = caja.size * 0.5f;
        return Mathf.Abs(local.x) <= mitad.x
            && Mathf.Abs(local.y) <= mitad.y
            && Mathf.Abs(local.z) <= mitad.z;
    }

    void OnTriggerEnter(Collider otro)
    {
        if (otro.GetComponent<ControladorPrimeraPersona>() != null && GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.NotificarJugadorEnZonaSegura(true);
        }
    }

    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponent<ControladorPrimeraPersona>() != null && GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.NotificarJugadorEnZonaSegura(false);
        }
    }
}
