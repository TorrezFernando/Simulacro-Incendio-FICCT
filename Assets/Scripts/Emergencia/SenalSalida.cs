using UnityEngine;

// Controla una señal de salida con Shader Graph (Assets/Shaders/SenalSalida.shadergraph).
// Cambia color y parpadeo según el estado: Normal, Emergencia o Bloqueada.
public class SenalSalida : MonoBehaviour
{
    public enum Estado { Normal, Emergencia, Bloqueada }

    [SerializeField] Renderer pantalla;
    [SerializeField] Color colorNormal = new Color(0.05f, 0.78f, 0.22f, 1f);
    [SerializeField] Color colorEmergencia = new Color(0.18f, 1f, 0.35f, 1f);
    [SerializeField] Color colorBloqueada = new Color(1f, 0.1f, 0.08f, 1f);
    [SerializeField] float velocidadEmergencia = 4.5f;
    [SerializeField] float velocidadBloqueada = 9.5f;

    Estado estadoActual = Estado.Normal;
    MaterialPropertyBlock propiedades;

    static readonly int IdColorEstado = Shader.PropertyToID("_ColorEstado");
    static readonly int IdVelocidad = Shader.PropertyToID("_Velocidad");
    static readonly int IdParpadeo = Shader.PropertyToID("_Parpadeo");

    public Estado EstadoActual => estadoActual;

    void Awake()
    {
        propiedades = new MaterialPropertyBlock();
        if (pantalla == null)
        {
            pantalla = GetComponentInChildren<Renderer>();
        }
    }

    void Start()
    {
        AplicarPropiedades();
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma += AlSonarAlarma;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlSonarAlarma -= AlSonarAlarma;
        }
    }

    void AlSonarAlarma()
    {
        if (estadoActual != Estado.Bloqueada)
        {
            EstablecerEstado(Estado.Emergencia);
        }
    }

    public void EstablecerEstado(Estado nuevoEstado)
    {
        estadoActual = nuevoEstado;
        AplicarPropiedades();
    }

    void AplicarPropiedades()
    {
        if (pantalla == null)
        {
            return;
        }

        Color color = colorNormal;
        float velocidad = 0f;
        float parpadeo = 0f;

        switch (estadoActual)
        {
            case Estado.Emergencia:
                color = colorEmergencia;
                velocidad = velocidadEmergencia;
                parpadeo = 0.75f;
                break;
            case Estado.Bloqueada:
                color = colorBloqueada;
                velocidad = velocidadBloqueada;
                parpadeo = 1f;
                break;
        }

        pantalla.GetPropertyBlock(propiedades);
        propiedades.SetColor(IdColorEstado, color);
        propiedades.SetFloat(IdVelocidad, velocidad);
        propiedades.SetFloat(IdParpadeo, parpadeo);
        pantalla.SetPropertyBlock(propiedades);
    }
}
