using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// La vida del jugador. Si toca el fuego se prende: pierde vida poco a poco,
// la pantalla se pone roja y ve llamas. El humo también le quita vida (RecibirDano).
// Si la vida llega a 0, pierde.
public class SaludJugador : MonoBehaviour
{
    // Balance final FICCT: vidaMaxima = 100, danoPorSegundo = 12 (fuego directo), segundosEnLlamas = 1.5 (~18 HP por roce).
    [Header("Vida")]
    [SerializeField] float vidaMaxima = 100f;
    [SerializeField] float danoPorSegundo = 12f;
    [SerializeField] float segundosEnLlamas = 1.5f;   // sigue ardiendo un rato después de salir del fuego

    [Header("Referencias")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Slider barraVida;
    [SerializeField] Image pantallaRoja;
    [SerializeField] ParticleSystem llamasEnVista;
    [SerializeField] AudioSource sonidoQuemadura;
    [SerializeField] GameObject mensajeFinal;       // opcional: en FICCT lo reemplaza la pantalla de resultados

    float vida;
    float tiempoEnLlamas;   // segundos que le quedan ardiendo
    bool derrotado;
    bool efectosEncendidos;

    // Avisa al GestorSimulacro cuando el jugador pierde.
    public event System.Action AlMorir;

    public static bool Invulnerable;   // solo para el recorrido automático del video
    public float Vida => vida;
    public float VidaMaxima => vidaMaxima;
    public bool Derrotado => derrotado;

    void Start()
    {
        vida = vidaMaxima;
        if (barraVida != null)
        {
            barraVida.maxValue = vidaMaxima;
            barraVida.value = vida;
        }
        if (mensajeFinal != null)
        {
            mensajeFinal.SetActive(false);
        }
    }

    // La llama el fuego en cada cuadro mientras el jugador lo toca.
    public void Prender()
    {
        tiempoEnLlamas = segundosEnLlamas;
    }

    // Daño directo (por ejemplo el humo). La cantidad ya viene multiplicada por Time.deltaTime.
    public void RecibirDano(float cantidad)
    {
        if (derrotado || cantidad <= 0f || Invulnerable)
        {
            return;
        }
        vida -= cantidad;
        if (barraVida != null)
        {
            barraVida.value = vida;
        }
        if (vida <= 0f)
        {
            Perder();
        }
    }

    float proximoGolpeEstructural;

    // Golpe grave (techo que cae, caída de un piso): quita una fracción de la vida máxima.
    // Tras un golpe hay 4 s de gracia para que no lo repita un mismo derrumbe. Devuelve true si lo aplicó.
    public bool RecibirGolpeEstructural(float fraccionDeVidaMaxima)
    {
        if (derrotado || Time.time < proximoGolpeEstructural)
        {
            return false;
        }
        proximoGolpeEstructural = Time.time + 4f;
        RecibirDano(vidaMaxima * fraccionDeVidaMaxima);
        return true;
    }

    void Update()
    {
        if (derrotado)
        {
            // Con R se vuelve a cargar la escena (solo en la escena de clase, que usa mensajeFinal).
            if (mensajeFinal != null && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        bool ardiendo = tiempoEnLlamas > 0f;
        if (ardiendo)
        {
            tiempoEnLlamas -= Time.deltaTime;
            // Time.deltaTime son los segundos desde el cuadro anterior:
            // multiplicar por él hace que se pierda danoPorSegundo en cada segundo.
            RecibirDano(danoPorSegundo * Time.deltaTime);
            if (derrotado)
            {
                return;
            }
        }

        MostrarQuemadura(ardiendo);
    }

    void MostrarQuemadura(bool ardiendo)
    {
        // Cuanta menos vida, más roja la pantalla. Mientras arde, además titila.
        if (pantallaRoja != null)
        {
            float alfa = (1f - vida / vidaMaxima) * 0.5f;
            if (ardiendo)
            {
                alfa += 0.15f + Mathf.PingPong(Time.time * 2f, 0.15f);
            }
            Color color = pantallaRoja.color;
            color.a = alfa;
            pantallaRoja.color = color;
        }

        // Enciende o apaga las llamas y el sonido solo cuando cambia el estado.
        if (ardiendo && !efectosEncendidos)
        {
            efectosEncendidos = true;
            if (llamasEnVista != null) llamasEnVista.Play();
            if (sonidoQuemadura != null) sonidoQuemadura.Play();
        }
        else if (!ardiendo && efectosEncendidos)
        {
            efectosEncendidos = false;
            if (llamasEnVista != null) llamasEnVista.Stop();
            if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        }
    }

    void Perder()
    {
        derrotado = true;
        vida = 0f;
        if (barraVida != null) barraVida.value = 0f;
        if (controlador != null) controlador.enabled = false;   // ya no se mueve, y su OnDisable libera el ratón
        if (llamasEnVista != null) llamasEnVista.Stop();
        if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        if (mensajeFinal != null) mensajeFinal.SetActive(true);
        Debug.Log("El jugador perdió toda su vida.");
        AlMorir?.Invoke();
    }
}
