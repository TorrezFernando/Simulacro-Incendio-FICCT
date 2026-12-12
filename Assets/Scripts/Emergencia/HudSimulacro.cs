using UnityEngine;
using UnityEngine.UI;

// Actualiza el HUD en pantalla: vida, objetivo actual, misiones, aviso de interacción,
// estado del extintor y advertencia de humo/agachado.
public class HudSimulacro : MonoBehaviour
{
    [Header("Referencias de juego")]
    [SerializeField] SaludJugador saludJugador;
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] InteraccionJugador interaccion;
    [SerializeField] ExtintorJugador extintor;
    [SerializeField] DanoHumo danoHumo;

    [Header("Textos uGUI")]
    [SerializeField] Text textoVida;
    [SerializeField] Text textoObjetivo;
    [SerializeField] Text textoMisiones;
    [SerializeField] Text textoInteraccion;
    [SerializeField] GameObject panelInteraccion;
    [SerializeField] Text textoEstado;
    [SerializeField] Text textoAviso;
    [SerializeField] GameObject panelAviso;

    void Update()
    {
        GestorSimulacro simulacro = GestorSimulacro.Instancia;
        GestorEmergencia emergencia = GestorEmergencia.Instancia;

        if (textoVida != null && saludJugador != null)
        {
            int porcentaje = Mathf.CeilToInt(saludJugador.Vida);
            textoVida.text = $"VIDA: {porcentaje}%";
        }

        if (textoObjetivo != null)
        {
            textoObjetivo.text = ConstruirObjetivo(emergencia, simulacro);
        }

        if (textoMisiones != null && simulacro != null)
        {
            textoMisiones.text = ConstruirMisiones(simulacro);
        }

        if (textoInteraccion != null)
        {
            string prompt = interaccion != null ? interaccion.AvisoActual : string.Empty;
            if (string.IsNullOrEmpty(prompt) && simulacro != null && simulacro.JugadorEnPatio
                && emergencia != null && emergencia.AlarmaActiva && !simulacro.Terminado)
            {
                prompt = "[F] Finalizar evacuación ahora";
            }
            textoInteraccion.text = prompt;
            if (panelInteraccion != null)
            {
                panelInteraccion.SetActive(!string.IsNullOrEmpty(prompt));
            }
        }

        if (textoEstado != null)
        {
            textoEstado.text = ConstruirEstado();
        }

        if (textoAviso != null && simulacro != null)
        {
            string aviso = simulacro.AvisoActual;
            textoAviso.text = aviso;
            if (panelAviso != null)
            {
                panelAviso.SetActive(!string.IsNullOrEmpty(aviso));
            }
        }
    }

    static string ConstruirObjetivo(GestorEmergencia emergencia, GestorSimulacro simulacro)
    {
        if (emergencia == null || !emergencia.IncendioActivo)
        {
            return "OBJETIVO: Jornada normal en la FICCT (explorá el edificio)";
        }
        if (!emergencia.AlarmaActiva)
        {
            return "OBJETIVO: ¡Incendio detectado! Activá el pulsador de alarma [E]";
        }
        if (simulacro != null)
        {
            if (!simulacro.MisionPuertaCumplida)
            {
                return "OBJETIVO: Cerrá una puerta cortafuego [E] (cartel amarillo y luz roja: CPD en piso 1 y LAB REDES en piso 3)";
            }
            if (!simulacro.MisionRescatesCumplida)
            {
                return $"OBJETIVO: Guiá al patio al menos {simulacro.RescatesRequeridos} personas atrapadas/desorientadas";
            }
        }
        return "OBJETIVO: Evacuá hasta el Punto de Encuentro (Patio Sur)";
    }

    static string ConstruirMisiones(GestorSimulacro s)
    {
        string alarma = s.MisionAlarmaCumplida ? "[OK]" : "[ ]";
        string puerta = s.MisionPuertaCumplida ? "[OK]" : "[ ]";
        string rescates = s.MisionRescatesCumplida ? "[OK]" : "[ ]";
        string patio = s.JugadorEnPatio ? "[OK]" : "[ ]";

        int min = Mathf.FloorToInt(s.TiempoEvacuacion / 60f);
        int seg = Mathf.FloorToInt(s.TiempoEvacuacion % 60f);

        return $"MISIONES FICCT   ({min:00}:{seg:00})\n"
             + $"{alarma} Activar pulsador de alarma\n"
             + $"{puerta} Cerrar puerta cortafuego\n"
             + $"{rescates} Salvar atrapados/heridos: {s.PersonasRescatadas}/{s.RescatesRequeridos} (guiando: {s.PersonasSiguiendo})\n"
             + $"{patio} Evacuar al patio (A salvo: {s.PersonasSalvadas}/{s.PersonasTotal})\n"
             + $"PUNTAJE: {s.Puntaje} pts";
    }

    string ConstruirEstado()
    {
        string postura = controlador != null && controlador.Agachado
            ? "Postura: AGACHADO (menos daño por humo)"
            : "Postura: DE PIE [C / Ctrl para agacharse]";

        string humo = danoHumo != null && danoHumo.EnHumo
            ? " | ¡HUMO DENSO!"
            : string.Empty;

        string ext = extintor != null && extintor.TieneExtintor
            ? $"\nExtintor: {Mathf.CeilToInt(extintor.CargaNormalizada * 100f)}% [Clic Izq para apagar fuegos pequeños]"
            : "\nExtintor: Sin equipar (buscá uno en el pasillo)";

        return postura + humo + ext;
    }
}
