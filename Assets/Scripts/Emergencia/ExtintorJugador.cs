using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Extintor en manos del jugador: dispara partículas de espuma y usa raycast/spherecast
// para apagar fuegos pequeños. Los fuegos grandes no se apagan y muestran advertencia.
public class ExtintorJugador : MonoBehaviour
{
    [SerializeField] Transform camara;
    [SerializeField] GameObject modeloEnMano;
    [SerializeField] ParticleSystem chorroEspuma;
    [SerializeField] float alcance = 6.5f;
    [SerializeField] float radioImpacto = 0.4f;
    [SerializeField] float cargaMaxima = 100f;
    [SerializeField] float consumoPorSegundo = 10f;

    float cargaActual;
    bool tieneExtintor;
    bool disparando;
    float tiempoUltimoAvisoGrande;

    public static bool DisparoForzado;   // lo usa el recorrido automático del video
    public bool TieneExtintor => tieneExtintor;
    public bool EstaUsando => disparando;
    public float CargaNormalizada => cargaMaxima > 0f ? Mathf.Clamp01(cargaActual / cargaMaxima) : 0f;

    void Awake()
    {
        cargaActual = 0f;
        if (modeloEnMano != null)
        {
            modeloEnMano.SetActive(false);
        }
        if (chorroEspuma != null)
        {
            chorroEspuma.Stop();
        }
    }

    public void Recoger()
    {
        tieneExtintor = true;
        cargaActual = cargaMaxima;
        if (modeloEnMano != null)
        {
            modeloEnMano.SetActive(true);
        }
    }

    void Update()
    {
        if (MenuPausa.EstaPausado || Time.timeScale <= 0f)
        {
            ActualizarParticulas(false);
            return;
        }

        if (!tieneExtintor)
        {
            return;
        }

        bool quiereDisparar = (DisparoForzado && cargaActual > 0f) || (Mouse.current != null
            && Mouse.current.leftButton.isPressed
            && cargaActual > 0f
            && Cursor.lockState == CursorLockMode.Locked);

        ActualizarParticulas(quiereDisparar);

        if (!quiereDisparar)
        {
            return;
        }

        cargaActual = Mathf.Max(0f, cargaActual - consumoPorSegundo * Time.deltaTime);
        AplicarSobreFuego();
    }

    void OnDisable()
    {
        ActualizarParticulas(false);
    }

    void ActualizarParticulas(bool activo)
    {
        if (activo == disparando)
        {
            return;
        }
        disparando = activo;
        if (chorroEspuma != null)
        {
            if (disparando) chorroEspuma.Play();
            else chorroEspuma.Stop();
        }
    }

    void AplicarSobreFuego()
    {
        if (camara == null)
        {
            return;
        }

        Ray rayo = new Ray(camara.position, camara.forward);
        RaycastHit[] impactos = Physics.SphereCastAll(rayo, radioImpacto, alcance, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(impactos, CompararDistancia);

        for (int i = 0; i < impactos.Length; i++)
        {
            Collider col = impactos[i].collider;
            if (col == null || col.transform.IsChildOf(transform) || col.transform == transform)
            {
                continue;
            }

            Fuego fuego = col.GetComponentInParent<Fuego>();
            if (fuego != null && fuego.Encendido)
            {
                bool efecto = fuego.Apagar(Time.deltaTime);
                if (!efecto && fuego.EsGrande && Time.time - tiempoUltimoAvisoGrande > 2.5f)
                {
                    tiempoUltimoAvisoGrande = Time.time;
                    if (GestorSimulacro.Instancia != null)
                    {
                        GestorSimulacro.Instancia.MostrarAviso("¡Fuego demasiado grande! El extintor no puede apagarlo.");
                    }
                }
                else if (efecto && fuego.Apagado && GestorSimulacro.Instancia != null)
                {
                    GestorSimulacro.Instancia.MostrarAviso("¡Fuego pequeño extinguido!");
                }
                return;
            }

            // Si choca contra geometría sólida (pared/piso), se detiene el chorro.
            if (!col.isTrigger)
            {
                return;
            }
        }
    }

    static int CompararDistancia(RaycastHit a, RaycastHit b)
    {
        return a.distance.CompareTo(b.distance);
    }
}
