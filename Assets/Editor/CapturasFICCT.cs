using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Saca capturas de la escena FICCT desde varios puntos (para revisar el mapa sin jugar).
// Uso: -executeMethod CapturasFICCT.Sacar  (sin -nographics). Guarda PNG en <proyecto>/Capturas.
public static class CapturasFICCT
{
    [MenuItem("FICCT/Sacar capturas")]
    public static void Sacar()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/FICCT.unity");
        Shader sh = Shader.Find("FICCT/TextoConProfundidad");
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.enabled = false;
        foreach (TextMesh tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
        {
            if (sh == null || tm.font == null) continue;
            Material m = new Material(sh) { mainTexture = tm.font.material.mainTexture };
            tm.GetComponent<MeshRenderer>().sharedMaterial = m;
        }

        string carpeta = Path.Combine(Directory.GetCurrentDirectory(), "Capturas");
        Directory.CreateDirectory(carpeta);

        Sacar(carpeta, "01_frente_exterior", new Vector3(-6f, 6f, -30f), new Vector3(-2f, 2f, 0f));
        Sacar(carpeta, "02_galeria_asientos", new Vector3(-12f, 1.7f, -8f), new Vector3(-20f, 0.8f, -5f));
        Sacar(carpeta, "03_escalera_desde_pasillo_P1", new Vector3(-8f, 3.5f + 1.7f, -1.2f), new Vector3(-12f, 3.5f + 1.5f, 6f));
        Sacar(carpeta, "04_escalera_interior_tramo", new Vector3(-14.3f, 3.5f + 1.7f, 7f), new Vector3(-7f, 3.5f + 2.6f, 7f));
        Sacar(carpeta, "05_pasillo_P2_escalera_al_P3", new Vector3(-12f, 7f + 1.7f, 0.8f), new Vector3(-20f, 7f + 2.5f, -1f));
        Sacar(carpeta, "06_bano_P2", new Vector3(21.5f, 7f + 1.7f, 2.6f), new Vector3(21.5f, 7f + 0.8f, 9f));
        Sacar(carpeta, "07_zona_descanso_P2", new Vector3(15f, 7f + 1.7f, 0f), new Vector3(15f, 7f + 0.5f, 6f));
        Sacar(carpeta, "08_pasillo_P1_carteles", new Vector3(0f, 3.5f + 1.7f, 0f), new Vector3(12f, 3.5f + 2f, 0f));
        Sacar(carpeta, "10_escalera_exterior_P2", new Vector3(24.8f, 7f + 1.7f, 0.5f), new Vector3(27f, 7f + 0.5f, -5f));
        Sacar(carpeta, "11_puerta_ala_oeste_P2", new Vector3(-8f, 7f + 1.7f, 0f), new Vector3(-16f, 7f + 1.3f, 0f));
        Sacar(carpeta, "12_decano", new Vector3(-17.25f, 10.5f + 1.65f, 7.6f), new Vector3(-17.25f, 10.5f + 1.5f, 6f));
        Sacar(carpeta, "12b_decano_perfil", new Vector3(-16.4f, 10.5f + 1.62f, 6.9f), new Vector3(-17.25f, 10.5f + 1.6f, 6f));
        Sacar(carpeta, "12c_decano_cerca", new Vector3(-17.25f, 10.5f + 1.62f, 6.75f), new Vector3(-17.25f, 10.5f + 1.6f, 6f));
        Sacar(carpeta, "09_planta_aerea", new Vector3(0f, 60f, -12f), new Vector3(0f, 0f, -11.9f));
        Sacar(carpeta, "13_frente_bis", new Vector3(-6f, 6f, -30f), new Vector3(-2f, 2f, 0f));
        Sacar(carpeta, "14_esquina_oeste", new Vector3(-36f, 4f, -24f), new Vector3(-20f, 7f, 0f));
        Sacar(carpeta, "15_aula_P2", new Vector3(0.8f, 7f + 1.7f, 2.8f), new Vector3(5.5f, 7f + 0.9f, 6.5f));
        Sacar(carpeta, "16_lab_redes", new Vector3(11.8f, 10.5f + 1.8f, 2.8f), new Vector3(17.5f, 10.5f + 0.9f, 6.5f));
        Sacar(carpeta, "17_biblioteca", new Vector3(2f, 1.8f, 2.6f), new Vector3(9f, 0.8f, 6.5f));
        Sacar(carpeta, "18_sala_reuniones", new Vector3(-14.6f, 7f + 1.8f, -2.6f), new Vector3(-17f, 7f + 0.6f, -6f));
        Sacar(carpeta, "19_oficina_decano", new Vector3(-16.4f, 10.5f + 1.8f, 2.6f), new Vector3(-17.5f, 10.5f + 0.7f, 7.5f));
        Debug.Log("[Capturas] listas en " + carpeta);
    }

    static void Sacar(string carpeta, string nombre, Vector3 pos, Vector3 mira)
    {
        GameObject go = new GameObject("CamCaptura");
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 300f;
        go.transform.position = pos;
        go.transform.LookAt(mira);
        var datos = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
        datos.renderPostProcessing = true;

        RenderTexture rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}
