using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Mejoras gráficas del escenario generado:
//  - Texturas procedurales que se repiten por metro (baldosas, yeso, hormigón, adoquines, madera, pasto, asfalto).
//  - Mallas de caja con UV en metros (la textura no se estira en paredes o losas largas).
//  - Post-procesado URP (tonemapping ACES, bloom, color, viñeta) y antialiasing en la cámara del jugador.
public static partial class ConstructorFICCT
{
    const string CarpetaTexturas = "Assets/Textures/FICCT";
    const string RutaMallas = "Assets/Scenes/FICCT_Mallas.asset";
    const string RutaPostProceso = "Assets/Settings/FICCT_PostProceso.asset";

    static readonly Dictionary<Vector3Int, Mesh> mallasCaja = new Dictionary<Vector3Int, Mesh>();
    static Mesh contenedorMallas;

    // ---------------------------------------------------------------------
    // MALLAS DE CAJA CON UV EN METROS
    // ---------------------------------------------------------------------

    static void IniciarMallas()
    {
        mallasCaja.Clear();
        contenedorMallas = null;
        if (AssetDatabase.LoadAssetAtPath<Object>(RutaMallas) != null)
        {
            AssetDatabase.DeleteAsset(RutaMallas);
        }
    }

    static Mesh MallaCajaUV(Vector3 tam)
    {
        Vector3Int clave = new Vector3Int(Mathf.RoundToInt(tam.x * 100f), Mathf.RoundToInt(tam.y * 100f), Mathf.RoundToInt(tam.z * 100f));
        if (mallasCaja.TryGetValue(clave, out Mesh existente))
        {
            return existente;
        }

        List<Vector3> v = new List<Vector3>();
        List<Vector3> n = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tri = new List<int>();
        Vector3[] normales = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 nor in normales)
        {
            Vector3 t1 = Mathf.Abs(nor.y) > 0.5f ? Vector3.right : Vector3.up;
            t1 = Vector3.Cross(nor, t1).normalized;
            Vector3 t2 = Vector3.Cross(t1, nor);
            Vector3 c = nor * 0.5f;
            int b = v.Count;
            Vector3[] esq = { c - t1 * 0.5f - t2 * 0.5f, c - t1 * 0.5f + t2 * 0.5f, c + t1 * 0.5f + t2 * 0.5f, c + t1 * 0.5f - t2 * 0.5f };
            foreach (Vector3 p in esq)
            {
                v.Add(p);
                n.Add(nor);
                if (Mathf.Abs(nor.x) > 0.5f) uv.Add(new Vector2(p.z * tam.z, p.y * tam.y));
                else if (Mathf.Abs(nor.y) > 0.5f) uv.Add(new Vector2(p.x * tam.x, p.z * tam.z));
                else uv.Add(new Vector2(p.x * tam.x, p.y * tam.y));
            }
            tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }

        Mesh m = new Mesh { name = $"Caja_{clave.x}x{clave.y}x{clave.z}" };
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        m.RecalculateTangents();

        if (contenedorMallas == null)
        {
            AsegurarCarpeta("Assets/Scenes");
            AssetDatabase.CreateAsset(m, RutaMallas);
            contenedorMallas = m;
        }
        else
        {
            AssetDatabase.AddObjectToAsset(m, contenedorMallas);
        }
        mallasCaja[clave] = m;
        return m;
    }

    // ---------------------------------------------------------------------
    // TEXTURAS PROCEDURALES (en gris: el color lo pone el material)
    // ---------------------------------------------------------------------

    static void AplicarTextura(Material mat, string tipo, float repeticionesPorMetro)
    {
        Texture2D tex = ObtenerTextura(tipo);
        if (mat == null || tex == null)
        {
            return;
        }
        Vector2 escala = new Vector2(repeticionesPorMetro, repeticionesPorMetro);
        if (mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", escala);
        }
        if (mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", tex);
            mat.SetTextureScale("_MainTex", escala);
        }
        EditorUtility.SetDirty(mat);
    }

    static Texture2D ObtenerTextura(string tipo)
    {
        AsegurarCarpeta("Assets/Textures");
        AsegurarCarpeta(CarpetaTexturas);
        string ruta = $"{CarpetaTexturas}/Tex_{tipo}.png";
        Texture2D existente = AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        if (existente != null)
        {
            return existente;
        }

        const int N = 256;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGB24, false);
        Color[] px = new Color[N * N];
        System.Random rng = new System.Random(tipo.GetHashCode());
        float[] variacionTesela = new float[64];
        for (int i = 0; i < variacionTesela.Length; i++) variacionTesela[i] = (float)rng.NextDouble();

        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float fino = Ruido(x, y, 64, 11) * 0.5f + Ruido(x, y, 32, 23) * 0.3f + Ruido(x, y, 128, 37) * 0.2f;
                float grueso = Ruido(x, y, 8, 51) * 0.6f + Ruido(x, y, 16, 67) * 0.4f;
                float g;
                switch (tipo)
                {
                    case "baldosa":
                    {
                        // 2x2 baldosas por textura (1 m), junta gris.
                        bool junta = (x % 128) < 3 || (y % 128) < 3;
                        int id = (x / 128) + (y / 128) * 2;
                        g = junta ? 0.62f : 0.9f + (variacionTesela[id] - 0.5f) * 0.06f + (fino - 0.5f) * 0.06f;
                        break;
                    }
                    case "yeso":
                        g = 0.93f + (fino - 0.5f) * 0.07f + (grueso - 0.5f) * 0.05f;
                        break;
                    case "hormigon":
                    {
                        bool junta = (y % 128) < 2;
                        g = junta ? 0.66f : 0.84f + (fino - 0.5f) * 0.14f + (grueso - 0.5f) * 0.12f;
                        break;
                    }
                    case "adoquin":
                    {
                        bool junta = (x % 64) < 3 || (y % 64) < 3;
                        int id = ((x / 64) + (y / 64) * 4) % variacionTesela.Length;
                        g = junta ? 0.58f : 0.84f + (variacionTesela[id] - 0.5f) * 0.12f + (fino - 0.5f) * 0.1f;
                        break;
                    }
                    case "madera":
                    {
                        float veta = Mathf.Sin((y / (float)N) * Mathf.PI * 2f * 9f + grueso * 7f);
                        g = 0.78f + veta * 0.08f + (fino - 0.5f) * 0.08f;
                        break;
                    }
                    case "pasto":
                        g = 0.7f + (Ruido(x, y, 128, 79) - 0.5f) * 0.35f + (grueso - 0.5f) * 0.25f;
                        break;
                    case "asfalto":
                        g = 0.78f + (Ruido(x, y, 128, 91) - 0.5f) * 0.3f + (grueso - 0.5f) * 0.1f;
                        break;
                    default:
                        g = 0.85f + (fino - 0.5f) * 0.12f;
                        break;
                }
                g = Mathf.Clamp01(g);
                px[y * N + x] = new Color(g, g, g, 1f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), ruta), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
        TextureImporter imp = AssetImporter.GetAtPath(ruta) as TextureImporter;
        if (imp != null)
        {
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.filterMode = FilterMode.Trilinear;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    // Ruido de valor que se repite cada 256 px (la textura empalma sin costuras).
    static float Ruido(int x, int y, int celdas, int semilla)
    {
        float paso = 256f / celdas;
        float fx = x / paso, fy = y / paso;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float tx = fx - x0, ty = fy - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float a = Hash((x0) % celdas, (y0) % celdas, semilla);
        float b = Hash((x0 + 1) % celdas, (y0) % celdas, semilla);
        float c = Hash((x0) % celdas, (y0 + 1) % celdas, semilla);
        float d = Hash((x0 + 1) % celdas, (y0 + 1) % celdas, semilla);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + s * 982451653;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535f;
        }
    }

    // ---------------------------------------------------------------------
    // POST-PROCESADO E ILUMINACIÓN AMBIENTE
    // ---------------------------------------------------------------------

    static void ConfigurarAmbiente()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.67f, 0.76f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.52f, 0.52f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.29f, 0.27f);
    }

    static void ConfigurarPostProceso(Camera cam)
    {
        UniversalAdditionalCameraData datos = cam.GetUniversalAdditionalCameraData();
        datos.renderPostProcessing = true;
        datos.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        datos.antialiasingQuality = AntialiasingQuality.Medium;

        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(RutaPostProceso) != null)
        {
            AssetDatabase.DeleteAsset(RutaPostProceso);
        }
        VolumeProfile perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(perfil, RutaPostProceso);

        Tonemapping tono = perfil.Add<Tonemapping>(true);
        tono.mode.value = TonemappingMode.ACES;
        Bloom bloom = perfil.Add<Bloom>(true);
        bloom.threshold.value = 1.0f;
        bloom.intensity.value = 0.45f;
        bloom.scatter.value = 0.65f;
        ColorAdjustments color = perfil.Add<ColorAdjustments>(true);
        color.postExposure.value = 0.35f;
        color.contrast.value = 12f;
        color.saturation.value = 12f;
        color.colorFilter.value = Color.white;
        color.hueShift.value = 0f;
        Vignette vineta = perfil.Add<Vignette>(true);
        vineta.intensity.value = 0.2f;
        vineta.smoothness.value = 0.45f;
        vineta.color.value = Color.black;
        vineta.center.value = new Vector2(0.5f, 0.5f);

        foreach (VolumeComponent c in perfil.components)
        {
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, perfil);
        }
        EditorUtility.SetDirty(perfil);

        GameObject volObj = new GameObject("PostProceso");
        Volume vol = volObj.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = perfil;
    }
}
