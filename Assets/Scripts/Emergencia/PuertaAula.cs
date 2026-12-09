using System.Collections.Generic;
using UnityEngine;

// Puerta de aula o laboratorio con bisagra que se abre sola al acercarse el jugador o una persona
// y se cierra tras un retardo cuando nadie queda en el sensor de proximidad.
public class PuertaAula : MonoBehaviour
{
    [SerializeField] Transform pivoteHoja;
    [SerializeField] Collider colisionadorHoja;
    [SerializeField] float anguloAbierta = 90f;
    [SerializeField] float anguloCerrada = 0f;
    [SerializeField] float velocidadApertura = 300f;
    [SerializeField] float velocidadCierre = 200f;
    [SerializeField] float retardoCierre = 2f;
    [SerializeField] float radioVerificacion = 3.8f;

    readonly HashSet<Collider> ocupantes = new HashSet<Collider>();
    readonly List<Collider> aLimpiar = new List<Collider>();

    float anguloActual;
    float tiempoParaCerrar;
    bool abierta;

    public bool EstaAbierta => abierta;

    void Awake()
    {
        if (colisionadorHoja == null && pivoteHoja != null)
        {
            colisionadorHoja = pivoteHoja.GetComponentInChildren<Collider>();
        }
        anguloActual = anguloCerrada;
        AplicarRotacion();
        if (colisionadorHoja != null)
        {
            colisionadorHoja.enabled = true;
        }
    }

    void OnTriggerEnter(Collider otro)
    {
        if (EsEntidadQueAbre(otro))
        {
            ocupantes.Add(otro);
            abierta = true;
            tiempoParaCerrar = Time.time + retardoCierre;
        }
    }

    void OnTriggerExit(Collider otro)
    {
        if (ocupantes.Remove(otro) && ocupantes.Count == 0)
        {
            tiempoParaCerrar = Time.time + retardoCierre;
        }
    }

    void Update()
    {
        LimpiarOcupantesInvalidos();

        if (ocupantes.Count > 0)
        {
            abierta = true;
            tiempoParaCerrar = Time.time + retardoCierre;
        }
        else if (abierta && Time.time >= tiempoParaCerrar)
        {
            abierta = false;
        }

        float objetivo = abierta ? anguloAbierta : anguloCerrada;
        float velocidad = abierta ? velocidadApertura : velocidadCierre;

        if (!Mathf.Approximately(anguloActual, objetivo))
        {
            anguloActual = Mathf.MoveTowards(anguloActual, objetivo, velocidad * Time.deltaTime);
            AplicarRotacion();
        }

        ActualizarColisionHoja(objetivo);
    }

    void AplicarRotacion()
    {
        if (pivoteHoja != null)
        {
            pivoteHoja.localRotation = Quaternion.Euler(0f, anguloActual, 0f);
        }
    }

    void ActualizarColisionHoja(float objetivo)
    {
        if (colisionadorHoja == null)
        {
            return;
        }

        // Desactiva temporalmente la hoja durante el barrido para que nunca trabe al jugador.
        bool enMovimiento = Mathf.Abs(anguloActual - objetivo) > 1.5f;
        bool debeColisionar = !enMovimiento;

        if (debeColisionar && !colisionadorHoja.enabled && HayEntidadEnHoja())
        {
            if (!abierta)
            {
                abierta = true;
                tiempoParaCerrar = Time.time + retardoCierre;
            }
            debeColisionar = false;
        }

        if (colisionadorHoja.enabled != debeColisionar)
        {
            colisionadorHoja.enabled = debeColisionar;
        }
    }

    bool HayEntidadEnHoja()
    {
        Transform t = colisionadorHoja.transform;
        Vector3 mitad = t.lossyScale * 0.5f + new Vector3(0.06f, 0f, 0.16f);
        Collider[] superpuestos = Physics.OverlapBox(t.position, mitad, t.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < superpuestos.Length; i++)
        {
            Collider col = superpuestos[i];
            if (col != colisionadorHoja && EsEntidadQueAbre(col))
            {
                return true;
            }
        }
        return false;
    }

    void LimpiarOcupantesInvalidos()
    {
        if (ocupantes.Count == 0)
        {
            return;
        }

        aLimpiar.Clear();
        Vector3 centro = transform.TransformPoint(new Vector3(1f, 1.25f, 0f));
        float maxDistCuad = radioVerificacion * radioVerificacion;

        foreach (Collider col in ocupantes)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy
                || (col.transform.position - centro).sqrMagnitude > maxDistCuad)
            {
                aLimpiar.Add(col);
            }
        }

        for (int i = 0; i < aLimpiar.Count; i++)
        {
            ocupantes.Remove(aLimpiar[i]);
        }
    }

    static bool EsEntidadQueAbre(Collider otro)
    {
        if (otro == null)
        {
            return false;
        }
        return otro.GetComponentInParent<ControladorPrimeraPersona>() != null
            || otro.GetComponentInParent<PersonaEvacuando>() != null;
    }
}
