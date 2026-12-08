using UnityEngine;

// Pulsador manual de alarma de incendios (misión del jugador).
// Al interactuar con E dispara la alarma general en GestorEmergencia.
public class PulsadorAlarma : MonoBehaviour, IInteractuable
{
    [SerializeField] Renderer botonVisual;
    [SerializeField] Color colorReposo = new Color(0.85f, 0.1f, 0.1f, 1f);
    [SerializeField] Color colorActivado = new Color(0.15f, 0.9f, 0.25f, 1f);

    MaterialPropertyBlock propiedades;
    bool activado;

    static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int IdColor = Shader.PropertyToID("_Color");

    public string TextoAccion => "[E] Activar pulsador de alarma de incendio";

    public bool PuedeInteractuar => !activado
        && GestorEmergencia.Instancia != null
        && !GestorEmergencia.Instancia.AlarmaActiva;

    void Awake()
    {
        propiedades = new MaterialPropertyBlock();
    }

    void Start()
    {
        AplicarColor(colorReposo);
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

    public void Interactuar(GameObject jugador)
    {
        if (!PuedeInteractuar)
        {
            return;
        }

        activado = true;
        AplicarColor(colorActivado);
        GestorEmergencia.Instancia.SonarAlarma(true);

        if (GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.RegistrarAlarmaManual();
            GestorSimulacro.Instancia.MostrarAviso("¡Alarma activada! Evacuación en marcha.");
        }
    }

    void AlSonarAlarma()
    {
        activado = true;
        AplicarColor(colorActivado);
    }

    void AplicarColor(Color color)
    {
        if (botonVisual == null)
        {
            return;
        }
        botonVisual.GetPropertyBlock(propiedades);
        propiedades.SetColor(IdBaseColor, color);
        propiedades.SetColor(IdColor, color);
        botonVisual.SetPropertyBlock(propiedades);
    }
}
