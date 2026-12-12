using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Pantalla final del simulacro: muestra resultado (éxito/fracaso), tiempo de evacuación,
// personas salvadas, misiones cumplidas y botón para reiniciar la escena.
public class PantallaResultados : MonoBehaviour
{
    [SerializeField] GameObject panelRaiz;
    [SerializeField] Text textoTitulo;
    [SerializeField] Text textoMotivo;
    [SerializeField] Text textoResumen;
    [SerializeField] Text textoMisiones;
    [SerializeField] Button botonReiniciar;

    bool visible;

    public bool Visible => visible;

    void Awake()
    {
        if (panelRaiz != null)
        {
            panelRaiz.SetActive(false);
        }
        if (botonReiniciar != null)
        {
            botonReiniciar.onClick.AddListener(Reiniciar);
        }
    }

    void Update()
    {
        if (visible && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            Reiniciar();
        }
    }

    public void Mostrar(
        bool exito,
        string motivo,
        float tiempoSegundos,
        int salvadasTotal,
        int totalPersonas,
        int rescatadas,
        int totalNecesitadas,
        bool alarmaOk,
        bool puertaOk,
        bool rescatesOk,
        bool patioOk,
        int puntaje = 0,
        int puntajeMaximo = 0)
    {
        visible = true;

        if (textoTitulo != null)
        {
            textoTitulo.text = exito ? "¡EVACUACIÓN EXITOSA!" : "SIMULACRO FALLIDO";
            textoTitulo.color = exito
                ? new Color(0.25f, 0.95f, 0.35f, 1f)
                : new Color(1f, 0.3f, 0.25f, 1f);
        }

        if (textoMotivo != null)
        {
            textoMotivo.text = motivo;
        }

        int min = Mathf.FloorToInt(tiempoSegundos / 60f);
        int seg = Mathf.FloorToInt(tiempoSegundos % 60f);

        int misionesHechas = (alarmaOk ? 1 : 0) + (puertaOk ? 1 : 0) + (rescatesOk ? 1 : 0) + (patioOk ? 1 : 0);

        if (textoResumen != null)
        {
            textoResumen.text =
                $"Tiempo de evacuación: {min:00}:{seg:00}\n"
              + $"Personas evacuadas al patio: {salvadasTotal} / {totalPersonas}\n"
              + $"Personas atrapadas/desorientadas salvadas: {rescatadas} / {totalNecesitadas}\n"
              + $"Misiones cumplidas: {misionesHechas} / 4\n"
              + $"PUNTAJE: {puntaje} / {puntajeMaximo} pts  (estudiante 5, docente 10, decano 30)";
        }

        if (textoMisiones != null)
        {
            textoMisiones.text =
                $"Detalle de misiones:\n"
              + $"{(alarmaOk ? "[OK]" : "[X]")} Activar el pulsador de alarma\n"
              + $"{(puertaOk ? "[OK]" : "[X]")} Cerrar una puerta cortafuego para frenar el humo\n"
              + $"{(rescatesOk ? "[OK]" : "[X]")} Rescatar y guiar al menos 3 personas necesitadas\n"
              + $"{(patioOk ? "[OK]" : "[X]")} Evacuar con vida hasta el Punto de Encuentro";
        }

        if (panelRaiz != null)
        {
            panelRaiz.SetActive(true);
        }
    }

    public void Reiniciar()
    {
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
