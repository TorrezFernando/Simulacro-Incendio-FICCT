using UnityEngine;
using UnityEngine.InputSystem;

// Mueve al jugador en primera persona con CharacterController e Input Actions.
// Si no hay Input Actions asignadas usa teclado y ratón directamente.
// Con C o Ctrl izquierdo se agacha (útil para respirar menos humo).
[RequireComponent(typeof(CharacterController))]
public class ControladorPrimeraPersona : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] Transform camara;
    [SerializeField] InputActionReference accionMover;
    [SerializeField] InputActionReference accionMirar;
    [SerializeField] InputActionReference accionCorrer;

    [Header("Velocidades (m/s)")]
    [SerializeField] float velocidadCaminar = 3.2f;
    [SerializeField] float velocidadCorrer = 5.4f;
    [SerializeField] float gravedad = -20f;

    [Header("Mirada")]
    [SerializeField] float sensibilidad = 0.12f;
    [SerializeField] float limiteVertical = 85f;

    [Header("Agacharse")]
    [SerializeField] float velocidadAgachado = 1.6f;
    [SerializeField] float proporcionAgachado = 0.55f;   // altura agachado / altura de pie
    [SerializeField] float rapidezTransicion = 6f;       // metros por segundo al bajar o subir

    CharacterController controlador;
    float velocidadVertical;
    float giroVertical;

    float alturaDePie;
    float alturaActual;
    float pieCapsula;          // distancia del pivote al pie de la cápsula
    float alturaCamaraDePie;

    [Header("Caídas")]
    [SerializeField] float caidaMinimaDanina = 2.5f;     // metros; una caída mayor es un golpe grave

    bool enAire;
    float alturaInicioCaida;

    public Transform Camara => camara;
    public float FactorVelocidad { get; set; } = 1f;
    public bool PuedeCorrer { get; set; } = true;
    public event System.Action<float> AlAterrizar;

    public bool Agachado { get; private set; }
    public float Sensibilidad
    {
        get => sensibilidad;
        set => sensibilidad = Mathf.Clamp(value, 0.02f, 0.5f);
    }

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        alturaDePie = controlador.height;
        alturaActual = alturaDePie;
        pieCapsula = controlador.center.y - alturaDePie * 0.5f;
        if (camara != null)
        {
            alturaCamaraDePie = camara.localPosition.y;
        }
    }

    void OnEnable()
    {
        Habilitar(accionMover);
        Habilitar(accionMirar);
        Habilitar(accionCorrer);
        if (!MenuPausa.EstaPausado)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        if (MenuPausa.EstaPausado || Time.timeScale <= 0f)
        {
            return;
        }
        Mirar();
        Agacharse();
        Mover();
    }

    void Mirar()
    {
        Vector2 raton = LeerMirar() * sensibilidad;

        // El cuerpo gira a los lados y solo la cámara mira arriba y abajo.
        transform.Rotate(0f, raton.x, 0f);
        giroVertical = Mathf.Clamp(giroVertical - raton.y, -limiteVertical, limiteVertical);
        camara.localRotation = Quaternion.Euler(giroVertical, 0f, 0f);
    }

    void Agacharse()
    {
        Keyboard teclado = Keyboard.current;
        bool quiere = teclado != null && (teclado.cKey.isPressed || teclado.leftCtrlKey.isPressed);

        // Para volver a pararse hace falta espacio libre encima.
        if (!quiere && alturaActual < alturaDePie - 0.01f && HayTechoEncima())
        {
            quiere = true;
        }
        Agachado = quiere;

        float objetivo = Agachado ? alturaDePie * proporcionAgachado : alturaDePie;
        alturaActual = Mathf.MoveTowards(alturaActual, objetivo, rapidezTransicion * Time.deltaTime);

        // Cambia la cápsula sin mover el pie, y baja la cámara lo mismo que bajó la cabeza.
        controlador.height = alturaActual;
        Vector3 centro = controlador.center;
        centro.y = pieCapsula + alturaActual * 0.5f;
        controlador.center = centro;

        if (camara != null)
        {
            Vector3 posicion = camara.localPosition;
            posicion.y = alturaCamaraDePie - (alturaDePie - alturaActual);
            camara.localPosition = posicion;
        }
    }

    bool HayTechoEncima()
    {
        Vector3 cabeza = transform.position + Vector3.up * (pieCapsula + alturaActual + 0.05f);
        return Physics.Raycast(cabeza, Vector3.up, alturaDePie - alturaActual, ~0, QueryTriggerInteraction.Ignore);
    }

    void Mover()
    {
        Vector2 entrada = LeerMover();
        float velocidad = Agachado ? velocidadAgachado : (LeerCorrer() && PuedeCorrer ? velocidadCorrer : velocidadCaminar);
        velocidad *= FactorVelocidad;   // lo baja EstadoJugador con poca vida o con la cabeza en el humo

        // Convierte la tecla pulsada en una dirección según hacia dónde mira el jugador.
        Vector3 direccion = transform.right * entrada.x + transform.forward * entrada.y;
        Vector3 movimiento = direccion * velocidad;

        // La gravedad acumula velocidad hacia abajo mientras el jugador no toca el suelo.
        if (controlador.isGrounded && velocidadVertical < 0f)
        {
            velocidadVertical = -2f;
        }
        velocidadVertical += gravedad * Time.deltaTime;
        movimiento.y = velocidadVertical;

        controlador.Move(movimiento * Time.deltaTime);
        DetectarCaida();
    }

    // Mide cuánto cayó el jugador desde que dejó de pisar el suelo; si fue mucho, avisa al aterrizar.
    void DetectarCaida()
    {
        if (!controlador.isGrounded)
        {
            if (!enAire)
            {
                enAire = true;
                alturaInicioCaida = transform.position.y;
            }
            alturaInicioCaida = Mathf.Max(alturaInicioCaida, transform.position.y);
            return;
        }
        if (enAire)
        {
            enAire = false;
            float caida = alturaInicioCaida - transform.position.y;
            if (caida >= caidaMinimaDanina)
            {
                AlAterrizar?.Invoke(caida);
            }
        }
    }

    // CharacterController impide mover al jugador directamente: se apaga, se mueve y se enciende.
    public void Teletransportar(Vector3 posicion)
    {
        controlador.enabled = false;
        transform.position = posicion;
        controlador.enabled = true;
        velocidadVertical = 0f;
        enAire = false;
    }

    // --- Lectura de entrada: Input Actions si existen, si no teclado/ratón directo ---

    static void Habilitar(InputActionReference referencia)
    {
        if (referencia != null && referencia.action != null)
        {
            referencia.action.Enable();
        }
    }

    Vector2 LeerMover()
    {
        if (accionMover != null && accionMover.action != null)
        {
            return accionMover.action.ReadValue<Vector2>();
        }
        Keyboard teclado = Keyboard.current;
        if (teclado == null)
        {
            return Vector2.zero;
        }
        Vector2 valor = Vector2.zero;
        if (teclado.wKey.isPressed) valor.y += 1f;
        if (teclado.sKey.isPressed) valor.y -= 1f;
        if (teclado.dKey.isPressed) valor.x += 1f;
        if (teclado.aKey.isPressed) valor.x -= 1f;
        return Vector2.ClampMagnitude(valor, 1f);
    }

    Vector2 LeerMirar()
    {
        if (accionMirar != null && accionMirar.action != null)
        {
            return accionMirar.action.ReadValue<Vector2>();
        }
        return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
    }

    bool LeerCorrer()
    {
        if (accionCorrer != null && accionCorrer.action != null)
        {
            return accionCorrer.action.IsPressed();
        }
        return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
    }
}
