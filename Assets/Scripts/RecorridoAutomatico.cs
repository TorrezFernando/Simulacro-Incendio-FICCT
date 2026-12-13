using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

// Recorrido automático para grabar el video de presentación.
// Se activa solo si el juego se abre con "-recorrido" (y opcionalmente "-grabar <carpeta>" para guardar cuadros JPG a 30 fps).
// Hace las misiones como un jugador: pulsador, extintor, rescates (incluido el decano), puerta cortafuego,
// apaga un fuego, baja por la escalera de emergencia (la interior queda bloqueada) y llega al punto de encuentro.
public class RecorridoAutomatico : MonoBehaviour
{
    const float Velocidad = 3.3f;
    string carpeta;
    int cuadro, cuadrosFinal;
    CharacterController cc;
    Transform camara;
    float pitch;
    float ultimoProgreso;
    Vector3 ultimaPos;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        bool activo = false;
        string dir = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-recorrido") activo = true;
            if (args[i] == "-grabar" && i + 1 < args.Length) dir = args[i + 1];
        }
        if (!activo || FindAnyObjectByType<RecorridoAutomatico>() != null) return;
        GameObject jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador == null) return;
        RecorridoAutomatico r = jugador.AddComponent<RecorridoAutomatico>();
        r.carpeta = dir;
    }

    void Start()
    {
        cc = GetComponent<CharacterController>();
        ControladorPrimeraPersona control = GetComponent<ControladorPrimeraPersona>();
        if (control != null)
        {
            camara = control.Camara;
            control.enabled = false;
        }
        if (camara == null && Camera.main != null) camara = Camera.main.transform;
        InteraccionJugador inter = GetComponent<InteraccionJugador>();
        if (inter != null) inter.enabled = false;
        SaludJugador.Invulnerable = true;
        Cursor.lockState = CursorLockMode.Locked;

        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
            Time.captureFramerate = 30;
            StartCoroutine(Grabar());
        }
        StartCoroutine(Guion());
    }

    IEnumerator Grabar()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(carpeta, $"f_{cuadro:00000}.jpg"), t.EncodeToJPG(88));
            Destroy(t);
            cuadro++;
            if (GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado)
            {
                if (++cuadrosFinal > 240) Application.Quit();
            }
        }
    }

    // ------------------------------------------------------------------
    IEnumerator Guion()
    {
        yield return Esperar(1.5f);
        yield return Mirar(transform.position + transform.forward * 5f + Vector3.left * 3f, 1.2f);
        yield return Mirar(transform.position + transform.forward * 5f + Vector3.right * 3f, 1.2f);
        // Recorrido corto por un aula amueblada antes de la alarma.
        Vector3 inicio = transform.position;
        yield return IrA(new Vector3(2.2f, inicio.y, 2.9f), 0.4f);
        yield return Mirar(new Vector3(6.6f, inicio.y + 1.5f, 5.6f), 2.2f);
        yield return Mirar(new Vector3(1f, inicio.y + 0.6f, 7.5f), 2f);

        // Espera a que empiece el incendio y activa el pulsador del piso 4.
        float limite = Time.time + 12f;
        while (Time.time < limite && (GestorEmergencia.Instancia == null || !GestorEmergencia.Instancia.IncendioActivo)) yield return null;
        PulsadorAlarma pulsador = MasCercano<PulsadorAlarma>(transform.position);
        if (pulsador != null)
        {
            yield return IrA(pulsador.transform.position + new Vector3(0f, -1.35f, -0.9f), 0.2f);
            yield return Mirar(pulsador.transform.position, 0.8f);
            pulsador.Interactuar(gameObject);
            yield return Esperar(1.5f);
        }

        // Extintor del piso.
        ExtintorRecogible ext = MasCercano<ExtintorRecogible>(transform.position);
        if (ext != null)
        {
            yield return IrA(ext.transform.position + new Vector3(0f, 0f, -0.8f), 0.2f);
            yield return Mirar(ext.transform.position + Vector3.up * 0.5f, 0.6f);
            ext.Interactuar(gameObject);
            yield return Esperar(1f);
        }

        yield return Rescatar("Estudiante_Bano_P4");
        yield return Rescatar("Persona_Atrapada_P4");
        yield return Rescatar("Decano_P3");

        // Cierra la puerta cortafuego del LAB REDES (piso 3).
        PuertaCortafuego puerta = null;
        foreach (PuertaCortafuego p in FindObjectsByType<PuertaCortafuego>(FindObjectsSortMode.None))
            if (Mathf.Abs(p.transform.position.y - 10.5f) < 1f) puerta = p;
        if (puerta != null)
        {
            yield return IrA(puerta.transform.position + new Vector3(1f, 0f, -1.4f), 0.3f);
            yield return Mirar(puerta.transform.position + new Vector3(1f, 1.4f, 0.5f), 0.8f);
            yield return Mirar(puerta.transform.position + new Vector3(2.5f, 1f, 4f), 1.6f);
            if (!puerta.EstaCerrada) puerta.Interactuar(gameObject);
            yield return Esperar(2f);
        }

        // Baja al piso 2 y apaga el fuego del pasillo.
        GameObject fuegoP2 = GameObject.Find("Fuego_Pequeno_PasilloP2");
        if (fuegoP2 != null)
        {
            yield return IrA(fuegoP2.transform.position + new Vector3(-3.2f, 0f, 0.6f), 0.4f);
        }

        // Evacuación: el NavMesh elige la escalera de emergencia porque la interior está bloqueada.
        GameObject punto = GameObject.Find("PuntoEncuentro");
        if (punto != null)
        {
            yield return IrA(punto.transform.position + new Vector3(0f, 0f, 2f), 0.6f);
            yield return Mirar(transform.position + new Vector3(0f, 1.2f, 6f), 1.5f);
            float espera = Time.time + 25f;
            while (Time.time < espera && GestorSimulacro.Instancia != null && !GestorSimulacro.Instancia.MisionRescatesCumplida) yield return null;
            yield return Esperar(2f);
            if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.FinalizarPorJugadorEnPatio();
        }

        // Deja ver la pantalla de resultados unos segundos y cierra.
        for (int i = 0; i < 210; i++) yield return null;
        ExtintorJugador.DisparoForzado = false;
        Application.Quit();
    }

    IEnumerator Rescatar(string nombre)
    {
        GameObject p = GameObject.Find(nombre);
        if (p == null) yield break;
        yield return IrA(p.transform.position, 1.5f);
        yield return Mirar(p.transform.position + Vector3.up * 1.5f, 0.8f);
        PersonaRescatable r = p.GetComponent<PersonaRescatable>();
        if (r != null && r.PuedeInteractuar) r.Interactuar(gameObject);
        yield return Esperar(1.2f);
    }

    // ------------------------------------------------------------------
    // Caminar por el NavMesh hasta "destino" (recalcula la ruta; apaga fuegos chicos que encuentra).
    IEnumerator IrA(Vector3 destino, float tolerancia)
    {
        float fin = Time.time + 90f;
        ultimoProgreso = Time.time;
        ultimaPos = transform.position;
        while (Time.time < fin)
        {
            Vector3 pies = transform.position;
            if (Horizontal(pies - destino) <= tolerancia && Mathf.Abs(pies.y - destino.y) < 1.2f) yield break;

            Fuego f = FuegoCercano();
            if (f != null) { yield return Apagar(f); continue; }

            NavMeshPath ruta = new NavMeshPath();
            Vector3 desde = pies, hasta = destino;
            if (NavMesh.SamplePosition(pies, out NavMeshHit a, 2f, NavMesh.AllAreas)) desde = a.position;
            if (NavMesh.SamplePosition(destino, out NavMeshHit b, 2f, NavMesh.AllAreas)) hasta = b.position;
            NavMesh.CalculatePath(desde, hasta, NavMesh.AllAreas, ruta);
            Vector3 objetivo = hasta;
            if (ruta.corners.Length >= 2)
            {
                objetivo = ruta.corners[1];
                if (Horizontal(objetivo - pies) < 0.25f && ruta.corners.Length >= 3) objetivo = ruta.corners[2];
            }
            Avanzar(objetivo);

            if (Horizontal(transform.position - ultimaPos) > 0.5f) { ultimaPos = transform.position; ultimoProgreso = Time.time; }
            else if (Time.time - ultimoProgreso > 2f)
            {
                // Trabado con un mueble: salta al siguiente punto de la ruta.
                cc.enabled = false;
                transform.position = objetivo + Vector3.up * 0.05f;
                cc.enabled = true;
                ultimoProgreso = Time.time;
            }
            yield return null;
        }
    }

    void Avanzar(Vector3 objetivo)
    {
        Vector3 d = objetivo - transform.position;
        Vector3 h = new Vector3(d.x, 0f, d.z);
        float dt = Time.deltaTime;
        if (h.sqrMagnitude > 0.0001f)
        {
            Quaternion rot = Quaternion.LookRotation(h.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, rot, 220f * dt);
        }
        Vector3 paso = h.normalized * Mathf.Min(Velocidad * dt, h.magnitude);
        float subida = Mathf.Clamp(d.y, -1f, 1f);
        paso.y = subida > 0.05f ? subida * 4f * dt : -3f * dt;
        cc.Move(paso);
        // Mirada: un poco hacia donde sube o baja la ruta.
        float objetivoPitch = h.magnitude > 0.3f ? Mathf.Clamp(-Mathf.Atan2(d.y, h.magnitude) * Mathf.Rad2Deg * 0.6f, -20f, 20f) + 4f : 4f;
        pitch = Mathf.Lerp(pitch, objetivoPitch, 4f * dt);
        if (camara != null) camara.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    Fuego FuegoCercano()
    {
        ExtintorJugador ej = GetComponent<ExtintorJugador>();
        if (ej == null || !ej.TieneExtintor || ej.CargaNormalizada <= 0.05f) return null;
        foreach (Fuego f in Fuego.Todos)
        {
            if (f == null || !f.Encendido || f.Apagado || f.EsGrande) continue;
            Vector3 d = f.transform.position - transform.position;
            if (Mathf.Abs(d.y) < 1.5f && Horizontal(d) < 4.2f) return f;
        }
        return null;
    }

    IEnumerator Apagar(Fuego f)
    {
        float fin = Time.time + 8f;
        while (f != null && f.Encendido && !f.Apagado && Time.time < fin)
        {
            Vector3 d = f.transform.position - transform.position;
            Vector3 h = new Vector3(d.x, 0f, d.z);
            if (h.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(h), 200f * Time.deltaTime);
            if (Horizontal(d) > 2.6f) cc.Move(h.normalized * Velocidad * 0.5f * Time.deltaTime + Vector3.down * 0.05f);
            pitch = Mathf.Lerp(pitch, 22f, 4f * Time.deltaTime);
            if (camara != null) camara.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            ExtintorJugador.DisparoForzado = Quaternion.Angle(transform.rotation, Quaternion.LookRotation(h)) < 12f;
            yield return null;
        }
        ExtintorJugador.DisparoForzado = false;
        yield return Esperar(0.8f);
    }

    IEnumerator Mirar(Vector3 punto, float segundos)
    {
        float fin = Time.time + segundos;
        while (Time.time < fin)
        {
            Vector3 d = punto - (camara != null ? camara.position : transform.position);
            Vector3 h = new Vector3(d.x, 0f, d.z);
            if (h.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(h), 160f * Time.deltaTime);
            float p = Mathf.Clamp(-Mathf.Atan2(d.y, h.magnitude) * Mathf.Rad2Deg, -40f, 40f);
            pitch = Mathf.Lerp(pitch, p, 5f * Time.deltaTime);
            if (camara != null) camara.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            cc.Move(Vector3.down * 0.05f);
            yield return null;
        }
    }

    IEnumerator Esperar(float s)
    {
        float fin = Time.time + s;
        while (Time.time < fin) { cc.Move(Vector3.down * 0.05f); yield return null; }
    }

    T MasCercano<T>(Vector3 p) where T : Component
    {
        T mejor = null;
        float dm = float.MaxValue;
        foreach (T c in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            float d = (c.transform.position - p).sqrMagnitude;
            if (d < dm) { dm = d; mejor = c; }
        }
        return mejor;
    }

    static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
