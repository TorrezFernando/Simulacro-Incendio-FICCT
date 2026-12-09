using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menú de pausa activado con Esc (o Start en mando).
// Congela tiempo y audio, libera el cursor, bloquea los controles del jugador
// y ofrece Continuar, Opciones (volumen, sensibilidad, calidad), Reiniciar y Salir.
public class MenuPausa : MonoBehaviour
{
    const string ClaveVolumen = "FICCT_VolumenGeneral";
    const string ClaveSensibilidad = "FICCT_SensibilidadMouse";
    const string ClaveCalidad = "FICCT_CalidadGrafica";

    public static MenuPausa Instancia { get; private set; }
    public static bool EstaPausado { get; private set; }

    [Header("Referencias de juego")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] InteraccionJugador interaccion;
    [SerializeField] ExtintorJugador extintor;
    [SerializeField] PantallaResultados pantallaResultados;

    [Header("Paneles")]
    [SerializeField] GameObject panelRaiz;
    [SerializeField] GameObject panelPrincipal;
    [SerializeField] GameObject panelOpciones;

    [Header("Botones menú principal")]
    [SerializeField] Button botonContinuar;
    [SerializeField] Button botonOpciones;
    [SerializeField] Button botonReiniciar;
    [SerializeField] Button botonSalir;

    [Header("Controles de opciones")]
    [SerializeField] Slider sliderVolumen;
    [SerializeField] Text textoValorVolumen;
    [SerializeField] Slider sliderSensibilidad;
    [SerializeField] Text textoValorSensibilidad;
    [SerializeField] Button botonCalidadBaja;
    [SerializeField] Button botonCalidadMedia;
    [SerializeField] Button botonCalidadAlta;
    [SerializeField] Text textoCalidadActual;
    [SerializeField] Button botonVolver;

    static readonly Color ColorBotonNormal = new Color(0.18f, 0.24f, 0.32f, 1f);
    static readonly Color ColorBotonActivo = new Color(0.16f, 0.56f, 0.82f, 1f);

    bool pausado;
    bool enOpciones;
    int nivelCalidadActual = 1;

    public bool Pausado => pausado;

    void Awake()
    {
        Instancia = this;
        pausado = false;
        enOpciones = false;
        EstaPausado = false;
        AudioListener.pause = false;

        if (panelRaiz != null) panelRaiz.SetActive(false);
        if (panelPrincipal != null) panelPrincipal.SetActive(true);
        if (panelOpciones != null) panelOpciones.SetActive(false);

        ConectarEventosUI();
        ConfigurarNavegacion();
    }

    void Start()
    {
        CargarPreferencias();
    }

    void OnDestroy()
    {
        if (Instancia == this)
        {
            Instancia = null;
        }
        if (pausado || EstaPausado)
        {
            EstaPausado = false;
            AudioListener.pause = false;
            Time.timeScale = 1f;
        }
    }

    void Update()
    {
        Keyboard teclado = Keyboard.current;
        Gamepad mando = Gamepad.current;

        bool pulsoPausa = (teclado != null && teclado.escapeKey.wasPressedThisFrame)
            || (mando != null && mando.startButton.wasPressedThisFrame);
        bool pulsoCancelarMando = mando != null && mando.buttonEast.wasPressedThisFrame;

        if (!pausado)
        {
            if (pulsoPausa && PuedePausar())
            {
                Pausar();
            }
            return;
        }

        if (enOpciones)
        {
            if (pulsoPausa || pulsoCancelarMando)
            {
                VolverAPrincipal();
                return;
            }
        }
        else if (pulsoPausa || pulsoCancelarMando)
        {
            Reanudar();
            return;
        }

        // Si se perdió el foco (p. ej. clic en el fondo), lo recupera al navegar con teclado o mando.
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null
            && HayEntradaNavegacion(teclado, mando))
        {
            Selectable porDefecto = enOpciones
                ? (sliderVolumen != null ? (Selectable)sliderVolumen : botonVolver)
                : botonContinuar;
            EnfocarControl(porDefecto);
        }
    }

    static bool HayEntradaNavegacion(Keyboard teclado, Gamepad mando)
    {
        if (teclado != null && (teclado.upArrowKey.wasPressedThisFrame || teclado.downArrowKey.wasPressedThisFrame
            || teclado.leftArrowKey.wasPressedThisFrame || teclado.rightArrowKey.wasPressedThisFrame
            || teclado.tabKey.wasPressedThisFrame))
        {
            return true;
        }
        if (mando != null && (mando.dpad.up.wasPressedThisFrame || mando.dpad.down.wasPressedThisFrame
            || mando.dpad.left.wasPressedThisFrame || mando.dpad.right.wasPressedThisFrame
            || mando.leftStick.ReadValue().sqrMagnitude > 0.25f))
        {
            return true;
        }
        return false;
    }

    bool PuedePausar()
    {
        if (GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado)
        {
            return false;
        }
        if (pantallaResultados != null && pantallaResultados.Visible)
        {
            return false;
        }
        return true;
    }

    public void Pausar()
    {
        if (pausado || !PuedePausar())
        {
            return;
        }

        pausado = true;
        enOpciones = false;
        EstaPausado = true;

        Time.timeScale = 0f;
        AudioListener.pause = true;

        if (controlador != null) controlador.enabled = false;
        if (interaccion != null) interaccion.enabled = false;
        if (extintor != null) extintor.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (panelRaiz != null) panelRaiz.SetActive(true);
        if (panelPrincipal != null) panelPrincipal.SetActive(true);
        if (panelOpciones != null) panelOpciones.SetActive(false);

        EnfocarControl(botonContinuar);
    }

    public void Reanudar()
    {
        if (!pausado)
        {
            return;
        }

        pausado = false;
        enOpciones = false;
        EstaPausado = false;

        if (panelOpciones != null) panelOpciones.SetActive(false);
        if (panelRaiz != null) panelRaiz.SetActive(false);

        Time.timeScale = 1f;
        AudioListener.pause = false;

        bool terminado = GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado;
        if (!terminado)
        {
            if (controlador != null) controlador.enabled = true;
            if (interaccion != null) interaccion.enabled = true;
            if (extintor != null) extintor.enabled = true;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        LimpiarFocoUI();
    }

    // Llamado por GestorSimulacro si el simulacro finaliza mientras estuviera abierto.
    public void CerrarPorFinSimulacro()
    {
        pausado = false;
        enOpciones = false;
        EstaPausado = false;
        AudioListener.pause = false;
        if (panelOpciones != null) panelOpciones.SetActive(false);
        if (panelRaiz != null) panelRaiz.SetActive(false);
    }

    public void AbrirOpciones()
    {
        if (!pausado)
        {
            return;
        }

        enOpciones = true;
        SincronizarControlesOpciones();

        if (panelPrincipal != null) panelPrincipal.SetActive(false);
        if (panelOpciones != null) panelOpciones.SetActive(true);

        EnfocarControl(sliderVolumen != null ? (Selectable)sliderVolumen : botonVolver);
    }

    public void VolverAPrincipal()
    {
        enOpciones = false;
        PlayerPrefs.Save();

        if (panelOpciones != null) panelOpciones.SetActive(false);
        if (panelPrincipal != null) panelPrincipal.SetActive(true);

        EnfocarControl(botonOpciones != null ? botonOpciones : botonContinuar);
    }

    public void ReiniciarSimulacro()
    {
        PlayerPrefs.Save();
        pausado = false;
        enOpciones = false;
        EstaPausado = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void Salir()
    {
        PlayerPrefs.Save();
        pausado = false;
        enOpciones = false;
        EstaPausado = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // -------------------------------------------------------------------------
    // OPCIONES (VOLUMEN, SENSIBILIDAD, CALIDAD GRÁFICA)
    // -------------------------------------------------------------------------

    void CargarPreferencias()
    {
        float volumen = Mathf.Clamp01(PlayerPrefs.GetFloat(ClaveVolumen, 1f));
        AplicarVolumen(volumen, guardar: false);

        float sensibilidadDefecto = controlador != null ? controlador.Sensibilidad : 0.12f;
        float sensibilidad = Mathf.Clamp(PlayerPrefs.GetFloat(ClaveSensibilidad, sensibilidadDefecto), 0.02f, 0.5f);
        AplicarSensibilidad(sensibilidad, guardar: false);

        int calidad = Mathf.Clamp(PlayerPrefs.GetInt(ClaveCalidad, 1), 0, 2);
        AplicarCalidad(calidad, guardar: false);

        SincronizarControlesOpciones();
    }

    void SincronizarControlesOpciones()
    {
        if (sliderVolumen != null)
        {
            sliderVolumen.SetValueWithoutNotify(AudioListener.volume);
        }
        ActualizarTextoVolumen(AudioListener.volume);

        float sens = controlador != null ? controlador.Sensibilidad : PlayerPrefs.GetFloat(ClaveSensibilidad, 0.12f);
        if (sliderSensibilidad != null)
        {
            sliderSensibilidad.SetValueWithoutNotify(sens);
        }
        ActualizarTextoSensibilidad(sens);

        ActualizarVisualCalidad();
    }

    void AlCambiarVolumen(float valor)
    {
        AplicarVolumen(valor, guardar: true);
    }

    void AplicarVolumen(float valor, bool guardar)
    {
        float clamped = Mathf.Clamp01(valor);
        AudioListener.volume = clamped;
        ActualizarTextoVolumen(clamped);
        if (guardar)
        {
            PlayerPrefs.SetFloat(ClaveVolumen, clamped);
        }
    }

    void ActualizarTextoVolumen(float valor)
    {
        if (textoValorVolumen != null)
        {
            textoValorVolumen.text = $"{Mathf.RoundToInt(valor * 100f)}%";
        }
    }

    void AlCambiarSensibilidad(float valor)
    {
        AplicarSensibilidad(valor, guardar: true);
    }

    void AplicarSensibilidad(float valor, bool guardar)
    {
        float clamped = Mathf.Clamp(valor, 0.02f, 0.5f);
        if (controlador != null)
        {
            controlador.Sensibilidad = clamped;
        }
        ActualizarTextoSensibilidad(clamped);
        if (guardar)
        {
            PlayerPrefs.SetFloat(ClaveSensibilidad, clamped);
        }
    }

    void ActualizarTextoSensibilidad(float valor)
    {
        if (textoValorSensibilidad != null)
        {
            textoValorSensibilidad.text = $"{valor:0.00}";
        }
    }

    public void EstablecerCalidad(int nivel)
    {
        AplicarCalidad(nivel, guardar: true);
    }

    void AplicarCalidad(int nivel, bool guardar)
    {
        nivelCalidadActual = Mathf.Clamp(nivel, 0, 2);

        // Mapea Baja/Media/Alta de forma segura al rango de QualitySettings disponibles en el build.
        int totalNiveles = QualitySettings.names != null ? QualitySettings.names.Length : 0;
        if (totalNiveles > 0)
        {
            int indice = totalNiveles == 1
                ? 0
                : Mathf.Clamp(Mathf.RoundToInt(nivelCalidadActual * (totalNiveles - 1) / 2f), 0, totalNiveles - 1);
            QualitySettings.SetQualityLevel(indice, true);
        }

        // Ajustes efectivos en runtime (útil en Iris Xe incluso si el build tiene 1-2 perfiles base).
        switch (nivelCalidadActual)
        {
            case 0: // Baja
                QualitySettings.shadows = ShadowQuality.Disable;
                QualitySettings.shadowDistance = 0f;
                QualitySettings.lodBias = 0.7f;
                QualitySettings.globalTextureMipmapLimit = 1;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                if (GestorHumo.Instancia != null) GestorHumo.Instancia.EstablecerFactorCalidad(0.55f);
                break;

            case 1: // Media
                QualitySettings.shadows = ShadowQuality.HardOnly;
                QualitySettings.shadowDistance = 25f;
                QualitySettings.lodBias = 1.2f;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                if (GestorHumo.Instancia != null) GestorHumo.Instancia.EstablecerFactorCalidad(0.8f);
                break;

            default: // Alta
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowDistance = 45f;
                QualitySettings.lodBias = 2.0f;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                if (GestorHumo.Instancia != null) GestorHumo.Instancia.EstablecerFactorCalidad(1f);
                break;
        }

        ActualizarVisualCalidad();

        if (guardar)
        {
            PlayerPrefs.SetInt(ClaveCalidad, nivelCalidadActual);
        }
    }

    void ActualizarVisualCalidad()
    {
        ColorearBotonCalidad(botonCalidadBaja, nivelCalidadActual == 0);
        ColorearBotonCalidad(botonCalidadMedia, nivelCalidadActual == 1);
        ColorearBotonCalidad(botonCalidadAlta, nivelCalidadActual == 2);

        if (textoCalidadActual != null)
        {
            string etiqueta = nivelCalidadActual == 0 ? "Baja" : (nivelCalidadActual == 1 ? "Media" : "Alta");
            textoCalidadActual.text = $"Calidad gráfica: {etiqueta}";
        }
    }

    static void ColorearBotonCalidad(Button boton, bool activo)
    {
        if (boton == null)
        {
            return;
        }
        Color baseColor = activo ? ColorBotonActivo : ColorBotonNormal;
        ColorBlock cb = boton.colors;
        cb.normalColor = baseColor;
        cb.highlightedColor = Color.Lerp(baseColor, Color.white, 0.22f);
        cb.selectedColor = Color.Lerp(baseColor, Color.white, 0.28f);
        cb.pressedColor = baseColor * 0.8f;
        boton.colors = cb;
    }

    // -------------------------------------------------------------------------
    // CONEXIÓN DE EVENTOS Y NAVEGACIÓN TECLADO / MANDO
    // -------------------------------------------------------------------------

    void ConectarEventosUI()
    {
        if (botonContinuar != null) botonContinuar.onClick.AddListener(Reanudar);
        if (botonOpciones != null) botonOpciones.onClick.AddListener(AbrirOpciones);
        if (botonReiniciar != null) botonReiniciar.onClick.AddListener(ReiniciarSimulacro);
        if (botonSalir != null) botonSalir.onClick.AddListener(Salir);

        if (sliderVolumen != null) sliderVolumen.onValueChanged.AddListener(AlCambiarVolumen);
        if (sliderSensibilidad != null) sliderSensibilidad.onValueChanged.AddListener(AlCambiarSensibilidad);
        if (botonCalidadBaja != null) botonCalidadBaja.onClick.AddListener(() => EstablecerCalidad(0));
        if (botonCalidadMedia != null) botonCalidadMedia.onClick.AddListener(() => EstablecerCalidad(1));
        if (botonCalidadAlta != null) botonCalidadAlta.onClick.AddListener(() => EstablecerCalidad(2));
        if (botonVolver != null) botonVolver.onClick.AddListener(VolverAPrincipal);
    }

    void ConfigurarNavegacion()
    {
        // Navegación vertical cíclica en menú principal.
        EnlazarNavegacion(botonContinuar, arriba: botonSalir, abajo: botonOpciones, izq: null, der: null);
        EnlazarNavegacion(botonOpciones, arriba: botonContinuar, abajo: botonReiniciar, izq: null, der: null);
        EnlazarNavegacion(botonReiniciar, arriba: botonOpciones, abajo: botonSalir, izq: null, der: null);
        EnlazarNavegacion(botonSalir, arriba: botonReiniciar, abajo: botonContinuar, izq: null, der: null);

        // Navegación en panel de opciones (sliders usan Izq/Der para cambiar valor y Arriba/Abajo para moverse).
        EnlazarNavegacion(sliderVolumen, arriba: botonVolver, abajo: sliderSensibilidad, izq: null, der: null);
        EnlazarNavegacion(sliderSensibilidad, arriba: sliderVolumen, abajo: botonCalidadMedia, izq: null, der: null);

        EnlazarNavegacion(botonCalidadBaja, arriba: sliderSensibilidad, abajo: botonVolver, izq: botonCalidadAlta, der: botonCalidadMedia);
        EnlazarNavegacion(botonCalidadMedia, arriba: sliderSensibilidad, abajo: botonVolver, izq: botonCalidadBaja, der: botonCalidadAlta);
        EnlazarNavegacion(botonCalidadAlta, arriba: sliderSensibilidad, abajo: botonVolver, izq: botonCalidadMedia, der: botonCalidadBaja);

        EnlazarNavegacion(botonVolver, arriba: botonCalidadMedia, abajo: sliderVolumen, izq: null, der: null);
    }

    static void EnlazarNavegacion(Selectable control, Selectable arriba, Selectable abajo, Selectable izq, Selectable der)
    {
        if (control == null)
        {
            return;
        }
        Navigation nav = control.navigation;
        nav.mode = Navigation.Mode.Explicit;
        nav.selectOnUp = arriba;
        nav.selectOnDown = abajo;
        nav.selectOnLeft = izq;
        nav.selectOnRight = der;
        control.navigation = nav;
    }

    static void EnfocarControl(Selectable control)
    {
        if (control == null || EventSystem.current == null)
        {
            return;
        }
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(control.gameObject);
    }

    static void LimpiarFocoUI()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
