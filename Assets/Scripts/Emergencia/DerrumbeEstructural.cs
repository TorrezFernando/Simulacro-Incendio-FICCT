using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// El edificio se va destruyendo durante la emergencia:
//  - Pedazos del techo se desprenden y caen (aviso de polvo antes). Si caen sobre el jugador le quitan la mitad de la vida.
//  - Tramos del piso de los pisos 2 a 4 ("LosaFragil_*") se hunden y dejan huecos; el jugador que cae también pierde la mitad.
//  - Los escombros y los huecos llevan NavMeshObstacle con carving: las personas recalculan su ruta.
// Nunca se rompen las escaleras, las salidas ni el patio (solo losas del centro del edificio, lejos de las misiones).
public class DerrumbeEstructural : MonoBehaviour
{
    [SerializeField] float retrasoInicial = 50f;       // segundos tras empezar el incendio
    [SerializeField] float intervaloMinimo = 14f;
    [SerializeField] float intervaloMaximo = 22f;
    [SerializeField] float avisoTecho = 2.2f;
    [SerializeField] float avisoPiso = 3.5f;
    [SerializeField] int maximoTechos = 8;
    [SerializeField] int maximoPisos = 5;
    [SerializeField] float alturaPiso = 3.5f;
    [SerializeField] float alturaTecho = 3.3f;

    ControladorPrimeraPersona jugador;
    readonly List<Transform> losasFragiles = new List<Transform>();
    readonly List<Vector3> puntosProtegidos = new List<Vector3>();
    System.Random azar = new System.Random(20261212);
    Material materialPolvo;
    int techosCaidos;
    int pisosCaidos;
    bool iniciado;

    void Start()
    {
        jugador = FindFirstObjectByType<ControladorPrimeraPersona>();
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("LosaFragil_"))
            {
                losasFragiles.Add(t);
            }
        }
        foreach (PersonaRescatable p in FindObjectsByType<PersonaRescatable>(FindObjectsSortMode.None)) puntosProtegidos.Add(p.transform.position);
        foreach (PulsadorAlarma p in FindObjectsByType<PulsadorAlarma>(FindObjectsSortMode.None)) puntosProtegidos.Add(p.transform.position);
        foreach (ExtintorRecogible p in FindObjectsByType<ExtintorRecogible>(FindObjectsSortMode.None)) puntosProtegidos.Add(p.transform.position);
        foreach (PuertaCortafuego p in FindObjectsByType<PuertaCortafuego>(FindObjectsSortMode.None)) puntosProtegidos.Add(p.transform.position);

        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio += Iniciar;
            if (GestorEmergencia.Instancia.IncendioActivo)
            {
                Iniciar();
            }
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.AlIniciarIncendio -= Iniciar;
        }
    }

    void Iniciar()
    {
        if (iniciado)
        {
            return;
        }
        iniciado = true;
        Debug.Log($"[Derrumbe] Secuencia iniciada con {losasFragiles.Count} losas frágiles.");
        StartCoroutine(Secuencia());
    }

    bool Terminado()
    {
        return GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado;
    }

    IEnumerator Secuencia()
    {
        yield return new WaitForSeconds(retrasoInicial);
        int n = 0;
        while (!Terminado() && (techosCaidos < maximoTechos || pisosCaidos < maximoPisos))
        {
            bool toca_piso = n % 3 == 2;
            if (toca_piso && pisosCaidos < maximoPisos)
            {
                StartCoroutine(CaerPiso());
            }
            else if (techosCaidos < maximoTechos)
            {
                StartCoroutine(CaerTecho());
            }
            n++;
            yield return new WaitForSeconds(Aleatorio(intervaloMinimo, intervaloMaximo));
        }
    }

    float Aleatorio(float min, float max)
    {
        return min + (float)azar.NextDouble() * (max - min);
    }

    int PisoDe(float y)
    {
        return Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) / alturaPiso), 0, 4);
    }

    bool CercaDeProtegido(Vector3 pos, float radio)
    {
        foreach (Vector3 p in puntosProtegidos)
        {
            Vector2 d = new Vector2(pos.x - p.x, pos.z - p.z);
            if (d.magnitude < radio && Mathf.Abs(pos.y - p.y) < 4f)
            {
                return true;
            }
        }
        return false;
    }

    // ---------- Techo ----------

    IEnumerator CaerTecho()
    {
        techosCaidos++;
        int piso = (jugador != null && azar.NextDouble() < 0.45) ? PisoDe(jugador.transform.position.y) : azar.Next(0, 5);
        float suelo = piso * alturaPiso;

        Vector3 punto = Vector3.zero;
        bool encontrado = false;
        for (int intento = 0; intento < 12 && !encontrado; intento++)
        {
            float x, z;
            if (jugador != null && piso == PisoDe(jugador.transform.position.y) && azar.NextDouble() < 0.6)
            {
                float ang = Aleatorio(0f, 6.283f);
                float rad = Aleatorio(1.5f, 5.5f);
                x = jugador.transform.position.x + Mathf.Cos(ang) * rad;
                z = jugador.transform.position.z + Mathf.Sin(ang) * rad;
            }
            else
            {
                x = Aleatorio(-22f, 22f);
                z = Aleatorio(-8.5f, 8.5f);
            }
            x = Mathf.Clamp(x, -22f, 22f);
            z = Mathf.Clamp(z, -8.5f, 8.5f);
            punto = new Vector3(x, suelo, z);
            bool enEscalera = x > -15.5f && x < -5.5f && z > 1.5f;
            bool enAscensor = x > -10.5f && x < -6.5f && z > -6f && z < -1.5f;
            encontrado = !enEscalera && !enAscensor && !CercaDeProtegido(punto, 2.5f);
        }
        if (!encontrado)
        {
            yield break;
        }

        // Busca el techo real (la losa de arriba) para copiar su material y su altura.
        float yTecho = suelo + alturaTecho;
        Material material = null;
        if (Physics.Raycast(new Vector3(punto.x, suelo + 1f, punto.z), Vector3.up, out RaycastHit golpe, 3.6f, ~0, QueryTriggerInteraction.Ignore))
        {
            yTecho = golpe.point.y;
            Renderer r = golpe.collider.GetComponent<Renderer>();
            if (r != null) material = r.sharedMaterial;
        }

        CrearPolvo(new Vector3(punto.x, yTecho - 0.2f, punto.z), avisoTecho + 0.6f, 1.6f);
        if (jugador != null && Vector3.Distance(jugador.transform.position, punto) < 9f)
        {
            EstadoJugador.Mostrar("¡El techo está cediendo!", 2f);
        }
        yield return new WaitForSeconds(avisoTecho);
        if (Terminado())
        {
            yield break;
        }

        Debug.Log($"[Derrumbe] Cae un pedazo de techo en el piso {piso + 1}.");
        GameObject pieza = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieza.name = $"TechoCaido_{techosCaidos}";
        pieza.transform.SetParent(transform, true);
        pieza.transform.position = new Vector3(punto.x, yTecho - 0.13f, punto.z);
        pieza.transform.rotation = Quaternion.Euler(0f, Aleatorio(0f, 180f), 0f);
        pieza.transform.localScale = new Vector3(1.8f, 0.22f, 1.8f);
        Renderer rp = pieza.GetComponent<Renderer>();
        if (material != null) rp.sharedMaterial = material;
        Rigidbody rb = pieza.AddComponent<Rigidbody>();
        rb.mass = 150f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        PiezaCaida logica = pieza.AddComponent<PiezaCaida>();
        logica.Configurar(jugador, "¡Te cayó un pedazo del techo!", this);
    }

    // ---------- Piso ----------

    IEnumerator CaerPiso()
    {
        Transform losa = ElegirLosa();
        if (losa == null)
        {
            yield break;
        }
        pisosCaidos++;
        losasFragiles.Remove(losa);
        Vector3 centro = losa.position;

        if (jugador != null && Vector3.Distance(jugador.transform.position, centro) < 14f)
        {
            EstadoJugador.Mostrar("¡El piso está cediendo!", 2.5f);
        }
        CrearPolvo(centro + Vector3.up * 0.2f, avisoPiso + 0.8f, 3.2f);

        // Tiembla antes de caer.
        float t = 0f;
        while (t < avisoPiso)
        {
            t += Time.deltaTime;
            float amp = 0.012f + 0.02f * (t / avisoPiso);
            losa.position = centro + new Vector3(Mathf.Sin(t * 70f), 0f, Mathf.Cos(t * 63f)) * amp;
            yield return null;
        }
        losa.position = centro;

        // El hueco del piso de arriba no es transitable para las personas.
        GameObject hueco = new GameObject("HuecoPiso");
        hueco.transform.SetParent(transform, true);
        hueco.transform.position = centro;
        NavMeshObstacle obstaculoHueco = hueco.AddComponent<NavMeshObstacle>();
        obstaculoHueco.shape = NavMeshObstacleShape.Box;
        obstaculoHueco.size = new Vector3(4.2f, 2f, 4.2f);
        obstaculoHueco.carving = true;

        Debug.Log($"[Derrumbe] Se hunde {losa.name}.");
        // La losa cae de verdad hasta el piso de abajo.
        Collider col = losa.GetComponent<Collider>();
        if (col != null)
        {
            col.sharedMaterial = new PhysicsMaterial("SinRoce")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
        }
        Rigidbody rb = losa.gameObject.AddComponent<Rigidbody>();
        rb.mass = 400f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = Vector3.down * 2f;
        PiezaCaida logica = losa.gameObject.AddComponent<PiezaCaida>();
        logica.Configurar(null, null, this);
        CrearPolvo(centro, 2.5f, 3.5f);
    }

    Transform ElegirLosa()
    {
        Transform mejor = null;
        float mejorPuntaje = float.MaxValue;
        foreach (Transform l in losasFragiles)
        {
            if (l == null) continue;
            Vector3 p = l.position;
            // Las LosaFragil_* están solo al fondo de los ambientes (nunca pasillo, escaleras ni accesos).
            if (CercaDeProtegido(p, 3.6f))
            {
                continue;
            }
            float cerca = jugador != null ? Vector3.Distance(jugador.transform.position, p) : 0f;
            float puntaje = (float)azar.NextDouble() * 12f + cerca * 0.4f;   // prefiere cerca del jugador, con azar
            if (puntaje < mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                mejor = l;
            }
        }
        return mejor;
    }

    // ---------- Polvo ----------

    public void CrearPolvo(Vector3 posicion, float segundos, float radio)
    {
        if (materialPolvo == null && GestorHumo.Instancia != null && GestorHumo.Instancia.MaterialHumo != null)
        {
            materialPolvo = new Material(GestorHumo.Instancia.MaterialHumo);
        }
        if (materialPolvo == null)
        {
            return;
        }
        GameObject obj = new GameObject("PolvoDerrumbe");
        obj.transform.position = posicion;
        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = segundos;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startColor = new Color(0.6f, 0.56f, 0.5f, 0.45f);
        main.gravityModifier = 0.08f;
        main.maxParticles = 120;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emision = ps.emission;
        emision.rateOverTime = 45f;

        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Box;
        forma.scale = new Vector3(radio, 0.1f, radio);

        var colision = ps.collision;
        colision.enabled = false;

        ParticleSystemRenderer rend = obj.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = materialPolvo;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        ps.Play();
        Destroy(obj, segundos + 3f);
    }
}

// Un pedazo de techo o una losa que cae. Si golpea al jugador mientras cae le quita la mitad de la vida;
// al quedar quieto se convierte en escombro con NavMeshObstacle (carving).
public class PiezaCaida : MonoBehaviour
{
    ControladorPrimeraPersona jugador;
    string motivoGolpe;
    DerrumbeEstructural origen;
    Rigidbody rb;
    bool golpeo;
    bool tocoAlgo;
    float tiempoDesdeContacto;
    float tiempoVivo;
    bool congelado;

    public void Configurar(ControladorPrimeraPersona jugador, string motivo, DerrumbeEstructural origen)
    {
        this.jugador = jugador;
        motivoGolpe = motivo;
        this.origen = origen;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (congelado)
        {
            return;
        }
        tiempoVivo += Time.deltaTime;

        if (!tocoAlgo && !golpeo && jugador != null && motivoGolpe != null)
        {
            Vector3 p = jugador.transform.position;
            Vector2 horizontal = new Vector2(transform.position.x - p.x, transform.position.z - p.z);
            float y = transform.position.y;
            if (horizontal.magnitude < 1.3f && y > p.y + 0.2f && y < p.y + 2.2f)
            {
                golpeo = true;
                if (EstadoJugador.Instancia != null)
                {
                    EstadoJugador.Instancia.GolpeEstructural(motivoGolpe);
                }
            }
        }

        if (tocoAlgo)
        {
            tiempoDesdeContacto += Time.deltaTime;
            bool quieto = rb != null && rb.linearVelocity.sqrMagnitude < 0.04f;
            if ((tiempoDesdeContacto > 0.6f && quieto) || tiempoDesdeContacto > 4f || tiempoVivo > 12f)
            {
                Congelar();
            }
        }
        else if (tiempoVivo > 12f)
        {
            Congelar();
        }
    }

    void OnCollisionEnter(Collision colision)
    {
        if (!tocoAlgo)
        {
            tocoAlgo = true;
            if (origen != null)
            {
                origen.CrearPolvo(transform.position, 1.5f, 2.2f);
            }
        }
    }

    void Congelar()
    {
        congelado = true;
        if (rb != null)
        {
            rb.isKinematic = true;
        }
        NavMeshObstacle obstaculo = gameObject.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.size = new Vector3(1.05f, 6f, 1.05f);
        obstaculo.carving = true;
        obstaculo.carveOnlyStationary = false;
    }
}
