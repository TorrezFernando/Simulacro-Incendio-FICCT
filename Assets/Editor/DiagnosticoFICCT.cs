using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Comprueba que desde cada persona y desde el jugador hay camino por NavMesh hasta el punto de encuentro,
// y que desde cada piso se llega a la escalera de emergencia. Uso: -executeMethod DiagnosticoFICCT.Revisar
public static class DiagnosticoFICCT
{
    [MenuItem("FICCT/Diagnosticar caminos")]
    public static void Revisar()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/FICCT.unity");
        GameObject destinoObj = GameObject.Find("PuntoEncuentro");
        if (destinoObj == null)
        {
            Debug.LogError("[Diagnostico] No hay PuntoEncuentro.");
            return;
        }
        Vector3 destino = destinoObj.transform.position;
        // Antes de la emergencia los obstÃ¡culos de derrumbe estÃ¡n apagados (RutaBloqueada los enciende despuÃ©s).
        foreach (NavMeshObstacle o in Object.FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None)) o.enabled = false;
        int ok = 0, mal = 0;

        foreach (PersonaEvacuando p in Object.FindObjectsByType<PersonaEvacuando>(FindObjectsSortMode.None))
        {
            if (Probar(p.name, p.transform.position, destino)) ok++; else mal++;
        }
        GameObject jugador = GameObject.Find("Jugador");
        if (jugador != null)
        {
            if (Probar("Jugador", jugador.transform.position, destino)) ok++; else mal++;
        }
        // Desde la puerta de emergencia de cada piso hasta el suelo por la escalera exterior.
        for (int k = 1; k < 5; k++)
        {
            if (Probar($"PuertaEmergencia_N{k}", new Vector3(24.8f, k * 3.5f, 0f), destino)) ok++; else mal++;
        }
        // Sondas en las rampas de la escalera interior.
        Vector3[] sondas = { new Vector3(-10.5f, 1.75f, 7.25f), new Vector3(-12.5f, 0.6f, 7.25f), new Vector3(-8.5f, 2.9f, 7.25f), new Vector3(-10.5f, 5.25f, 3.75f), new Vector3(-6.75f, 3.5f, 5f), new Vector3(-14.25f, 0f, 3f) };
        foreach (Vector3 s in sondas)
        {
            bool hay = NavMesh.SamplePosition(s, out NavMeshHit h, 0.6f, NavMesh.AllAreas);
            Debug.Log($"[Diagnostico] Sonda {s}: {(hay ? "NavMesh en " + h.position : "SIN NavMesh")}");
        }
        NavMeshPath c2 = new NavMeshPath();
        NavMesh.CalculatePath(new Vector3(-14.25f, 0f, 3f), new Vector3(-6.75f, 3.5f, 5f), NavMesh.AllAreas, c2);
        Debug.Log($"[Diagnostico] Descanso PB -> descanso P1: {c2.status} esquinas: {string.Join(" ", System.Array.ConvertAll(c2.corners, c => c.ToString("F2")))}");
        Vector3[,] tramos = { { new Vector3(-14.25f, 0f, 3f), new Vector3(-10.5f, 1.88f, 7.25f) }, { new Vector3(-10.5f, 1.88f, 7.25f), new Vector3(-6.75f, 3.56f, 5f) }, { new Vector3(-6.75f, 3.56f, 5f), new Vector3(-6.75f, 3.56f, 0f) } };
        for (int i = 0; i < tramos.GetLength(0); i++)
        {
            NavMeshPath ct = new NavMeshPath();
            NavMesh.CalculatePath(tramos[i, 0], tramos[i, 1], NavMesh.AllAreas, ct);
            Debug.Log($"[Diagnostico] Tramo {i}: {ct.status} esquinas: {string.Join(" ", System.Array.ConvertAll(ct.corners, c => c.ToString("F2")))}");
        }
        string linea = "";
        for (float z = 3.0f; z >= -1.01f; z -= 0.2f)
        {
            bool h1 = NavMesh.SamplePosition(new Vector3(-6.75f, 3.55f, z), out NavMeshHit hh, 0.15f, NavMesh.AllAreas);
            linea += h1 ? "#" : ".";
        }
        Debug.Log($"[Diagnostico] Linea X=-6.75 N1 de Z 3 a -1: {linea}");
        string lineaB = "";
        for (float u = 0.0f; u <= 2.01f; u += 0.1f)
        {
            bool h2 = NavMesh.SamplePosition(new Vector3(-15f + u, 0.05f, 3.5f), out NavMeshHit hh2, 0.12f, NavMesh.AllAreas);
            lineaB += h2 ? "#" : ".";
        }
        Debug.Log($"[Diagnostico] Linea Z=3.5 PB de X -15 a -13: {lineaB}");
        for (float zz = 3f; zz <= 9.01f; zz += 1f)
        {
            string l = "";
            for (float x = -15f; x <= -11.99f; x += 0.15f)
            {
                bool h3 = NavMesh.SamplePosition(new Vector3(x, 0.05f + Mathf.Max(0f, (x + 13.5f) / 6f * 3.5f), zz), out NavMeshHit hh3, 0.12f, NavMesh.AllAreas);
                l += h3 ? "#" : ".";
            }
            Debug.Log($"[Diagnostico] PB Z={zz:0.0} X-15..-12: {l}");
        }
        Physics.SyncTransforms();
        foreach (Collider c in Physics.OverlapBox(new Vector3(-14.2f, 1.6f, 5.3f), new Vector3(0.6f, 1.5f, 0.5f), Quaternion.identity, 1 << 6, QueryTriggerInteraction.Collide))
            Debug.Log($"[Diagnostico] En el descanso PB: {c.name} (capa {LayerMask.LayerToName(c.gameObject.layer)}) padre {c.transform.parent?.name}");
        Debug.Log($"[Diagnostico] Capa Escenario = {LayerMask.NameToLayer("Escenario")}");
        bool enRampa = NavMesh.SamplePosition(new Vector3(-19.4f, 8.75f, -1.1f), out NavMeshHit hr, 0.5f, NavMesh.AllAreas);
        NavMeshPath cp = new NavMeshPath();
        NavMesh.CalculatePath(new Vector3(-23f, 7f, -1f), new Vector3(-13f, 10.5f, -1f), NavMesh.AllAreas, cp);
        float lp = 0f; for (int i = 1; i < cp.corners.Length; i++) lp += Vector3.Distance(cp.corners[i - 1], cp.corners[i]);
        Debug.Log($"[Diagnostico] EscaleraPasillo: rampa con NavMesh={enRampa}, camino P2->P3 {cp.status} largo {lp:0.0} m");
        for (int k = 0; k < 4; k++)
        {
            NavMeshPath cu = new NavMeshPath();
            NavMesh.CalculatePath(new Vector3(-14.25f, k * 3.5f, 2.6f), new Vector3(-14.25f, (k + 1) * 3.5f, 2.6f), NavMesh.AllAreas, cu);
            float lu = 0f; for (int i = 1; i < cu.corners.Length; i++) lu += Vector3.Distance(cu.corners[i - 1], cu.corners[i]);
            Debug.Log($"[Diagnostico] EscaleraU N{k}->N{k + 1}: {cu.status} largo {lu:0.0} m");
        }
        NavMeshBuildSettings cfg = NavMesh.GetSettingsByIndex(0);
        Debug.Log($"[Diagnostico] Agente: pendiente {cfg.agentSlope}, escalon {cfg.agentClimb}, alto {cfg.agentHeight}, radio {cfg.agentRadius}");
        Debug.Log($"[Diagnostico] Caminos completos: {ok}, incompletos: {mal}");
    }

    static bool Probar(string nombre, Vector3 desde, Vector3 hasta)
    {
        if (!NavMesh.SamplePosition(desde, out NavMeshHit a, 2f, NavMesh.AllAreas))
        {
            Debug.Log($"[Diagnostico] {nombre}: FUERA del NavMesh en {desde}");
            return false;
        }
        NavMeshPath camino = new NavMeshPath();
        NavMesh.CalculatePath(a.position, hasta, NavMesh.AllAreas, camino);
        bool completo = camino.status == NavMeshPathStatus.PathComplete;
        if (!completo)
        {
            Vector3 fin = camino.corners.Length > 0 ? camino.corners[camino.corners.Length - 1] : a.position;
            Debug.Log($"[Diagnostico] {nombre}: camino {camino.status}, llega hasta {fin}");
        }
        return completo;
    }
}

