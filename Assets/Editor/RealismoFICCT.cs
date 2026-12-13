using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Detalles para que el edificio se parezca a la FICCT real (fotos de Google Maps):
// fachada blanca con ventanas en franja y marcos, franjas de losa, marco rojo en los extremos,
// celosías blancas en la torre de la escalera, pórtico de ingreso, barandas de vidrio con pasamanos
// y fuego con núcleo brillante, chispas y luz con sombras.
public static partial class ConstructorFICCT
{
    static Material matVidrio, matVidrioBaranda, matMarco, matRojo, matPasamanos, matLlama, matChispa;

    static void PrepararMaterialesRealismo()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        matVidrio = GuardarMaterial("Mat_Vidrio", lit, new Color(0.45f, 0.58f, 0.66f, 0.38f), 0.95f);
        HacerTransparente(matVidrio);
        matVidrioBaranda = GuardarMaterial("Mat_VidrioBaranda", lit, new Color(0.7f, 0.85f, 0.9f, 0.22f), 0.95f);
        HacerTransparente(matVidrioBaranda);
        matMarco = GuardarMaterial("Mat_MarcoAluminio", lit, new Color(0.55f, 0.57f, 0.6f), 0.7f);
        if (matMarco.HasProperty("_Metallic")) matMarco.SetFloat("_Metallic", 0.8f);
        matRojo = GuardarMaterial("Mat_RojoFachada", lit, new Color(0.86f, 0.27f, 0.24f), 0.25f);
        matPasamanos = GuardarMaterial("Mat_Pasamanos", lit, new Color(0.35f, 0.36f, 0.38f), 0.75f);
        if (matPasamanos.HasProperty("_Metallic")) matPasamanos.SetFloat("_Metallic", 0.9f);

        Shader part = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        Texture2D suave = TexturaParticulaSuave();
        matLlama = GuardarMaterial("Mat_LlamaAditiva", part, new Color(1f, 0.62f, 0.25f, 1f), 0f);
        HacerAditivo(matLlama, suave);
        matChispa = GuardarMaterial("Mat_Chispa", part, new Color(1f, 0.8f, 0.4f, 1f), 0f);
        HacerAditivo(matChispa, suave);
    }

    static void HacerTransparente(Material m)
    {
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
    }

    static void HacerAditivo(Material m, Texture2D tex)
    {
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);   // aditivo
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        if (tex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        }
        EditorUtility.SetDirty(m);
    }

    static Texture2D TexturaParticulaSuave()
    {
        string ruta = $"{CarpetaTexturas}/Tex_ParticulaSuave.png";
        Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        if (t != null) return t;
        AsegurarCarpeta("Assets/Textures");
        AsegurarCarpeta(CarpetaTexturas);
        const int N = 128;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), ruta), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
        TextureImporter imp = AssetImporter.GetAtPath(ruta) as TextureImporter;
        if (imp != null)
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    // ---------------------------------------------------------------------
    // FACHADA
    // ---------------------------------------------------------------------

    // Muro exterior largo (norte o sur): antepecho, franja de vidrio con parantes, dintel y franja de losa.
    // En la torre de la escalera (norte, X -15..-6) lleva celosía blanca de piso a techo.
    static void MuroVentanas(Transform t, string nombre, float x0, float x1, bool norte, float y, int capa, PaletaMateriales mat)
    {
        if (matVidrio == null) PrepararMaterialesRealismo();
        float z = norte ? 9f : -9f;
        float afuera = norte ? 1f : -1f;
        List<Vector2> tramos = new List<Vector2>();
        const float e0 = -15f, e1 = -6f;
        if (norte && x0 < e1 && x1 > e0)
        {
            if (x0 < e0) tramos.Add(new Vector2(x0, e0));
            if (x1 > e1) tramos.Add(new Vector2(e1, x1));
            float c0 = Mathf.Max(x0, e0), c1 = Mathf.Min(x1, e1);
            Celosia(t, $"{nombre}_Celosia", c0, c1, z, y, afuera, capa, mat);
        }
        else
        {
            tramos.Add(new Vector2(x0, x1));
        }

        foreach (Vector2 tr in tramos)
        {
            float l = tr.y - tr.x, cx = (tr.x + tr.y) * 0.5f;
            CrearCaja($"{nombre}_Antepecho_{tr.x:0}", new Vector3(cx, y + 0.45f, z), new Vector3(l, 0.9f, GrosorPared), t, capa, mat.paredExterior);
            CrearCaja($"{nombre}_Dintel_{tr.x:0}", new Vector3(cx, y + 2.85f, z), new Vector3(l, 0.9f, GrosorPared), t, capa, mat.paredExterior);
            GameObject vidrio = CrearCaja($"{nombre}_Vidrio_{tr.x:0}", new Vector3(cx, y + 1.65f, z), new Vector3(l, 1.5f, 0.04f), t, capa, matVidrio);
            vidrio.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            int n = Mathf.Max(1, Mathf.RoundToInt(l / 1.5f));
            for (int i = 0; i <= n; i++)
            {
                float x = tr.x + l * i / n;
                GameObject parante = CrearCaja($"{nombre}_Parante_{tr.x:0}_{i}", new Vector3(x, y + 1.65f, z + afuera * 0.02f), new Vector3(0.07f, 1.5f, 0.12f), t, 0, matMarco);
                Object.DestroyImmediate(parante.GetComponent<Collider>());
            }
            GameObject travesano = CrearCaja($"{nombre}_Travesano_{tr.x:0}", new Vector3(cx, y + 0.92f, z + afuera * 0.06f), new Vector3(l, 0.06f, 0.14f), t, 0, matMarco);
            Object.DestroyImmediate(travesano.GetComponent<Collider>());
        }

        // Franja de losa (borde blanco que sobresale, como en el edificio real).
        GameObject franja = CrearCaja($"{nombre}_FranjaLosa", new Vector3((x0 + x1) * 0.5f, y - 0.05f, z + afuera * 0.17f), new Vector3(x1 - x0 + 0.3f, 0.45f, 0.16f), t, 0, mat.paredExterior);
        Object.DestroyImmediate(franja.GetComponent<Collider>());
    }

    static void Celosia(Transform t, string nombre, float x0, float x1, float z, float y, float afuera, int capa, PaletaMateriales mat)
    {
        float l = x1 - x0, cx = (x0 + x1) * 0.5f;
        GameObject col = CrearCaja($"{nombre}_Colision", new Vector3(cx, y + AlturaPared * 0.5f, z), new Vector3(l, AlturaPared, GrosorPared), t, capa, mat.paredExterior);
        col.GetComponent<Renderer>().enabled = false;
        for (float h = 0.15f; h < AlturaPared; h += 0.3f)
        {
            GameObject lama = CrearCaja($"{nombre}_Lama_{h:0.00}", new Vector3(cx, y + h, z + afuera * 0.05f), new Vector3(l, 0.06f, 0.3f), t, 0, mat.paredExterior);
            Object.DestroyImmediate(lama.GetComponent<Collider>());
        }
        // Parantes verticales que enmarcan la celosía.
        for (int i = 0; i < 2; i++)
        {
            GameObject p = CrearCaja($"{nombre}_Marco_{i}", new Vector3(i == 0 ? x0 + 0.15f : x1 - 0.15f, y + AlturaPared * 0.5f, z + afuera * 0.08f), new Vector3(0.3f, AlturaPared, 0.36f), t, 0, mat.paredExterior);
            Object.DestroyImmediate(p.GetComponent<Collider>());
        }
    }

    static void DetallesFachada(Transform padre, int capa, PaletaMateriales mat)
    {
        if (matVidrio == null) PrepararMaterialesRealismo();
        GameObject cont = new GameObject("Fachada");
        cont.transform.SetParent(padre, false);
        Transform t = cont.transform;
        float yBase = AlturaPiso - 0.2f;
        float yTope = Niveles * AlturaPiso + 0.6f;
        float alto = yTope - yBase;
        float yc = (yBase + yTope) * 0.5f;

        // Marco rojo en ambos extremos (como la esquina de la FICCT), envolviendo la esquina.
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * 24.2f;
            Visual(t, $"Rojo_Ext{s}_PilarN", new Vector3(x, yc, 8.7f), new Vector3(0.4f, alto, 0.9f), matRojo);
            Visual(t, $"Rojo_Ext{s}_PilarS", new Vector3(x, yc, -8.7f), new Vector3(0.4f, alto, 0.9f), matRojo);
            Visual(t, $"Rojo_Ext{s}_Arriba", new Vector3(x, yTope - 0.35f, 0f), new Vector3(0.4f, 0.7f, 18.3f), matRojo);
            Visual(t, $"Rojo_Ext{s}_Abajo", new Vector3(x, yBase + 0.2f, 0f), new Vector3(0.4f, 0.4f, 18.3f), matRojo);
            Visual(t, $"Rojo_Ext{s}_EsquinaN", new Vector3(s * 23.65f, yc, 9.2f), new Vector3(0.9f, alto, 0.4f), matRojo);
            Visual(t, $"Rojo_Ext{s}_EsquinaS", new Vector3(s * 23.65f, yc, -9.2f), new Vector3(0.9f, alto, 0.4f), matRojo);
        }

        // Celosía vertical blanca en el extremo oeste (pisos 2 a 4).
        for (float h = 2f * AlturaPiso + 0.2f; h < Niveles * AlturaPiso - 0.1f; h += 0.3f)
            Visual(t, $"CelosiaOeste_{h:0.0}", new Vector3(-24.25f, h, 0f), new Vector3(0.3f, 0.06f, 3.2f), mat.paredExterior);
        Visual(t, "CelosiaOeste_MarcoN", new Vector3(-24.3f, (2f * AlturaPiso + Niveles * AlturaPiso) * 0.5f, 1.75f), new Vector3(0.4f, (Niveles - 2) * AlturaPiso, 0.3f), mat.paredExterior);
        Visual(t, "CelosiaOeste_MarcoS", new Vector3(-24.3f, (2f * AlturaPiso + Niveles * AlturaPiso) * 0.5f, -1.75f), new Vector3(0.4f, (Niveles - 2) * AlturaPiso, 0.3f), mat.paredExterior);

        // Pretil de la azotea.
        float yPretil = Niveles * AlturaPiso + GrosorLosa + 0.45f;
        CrearCaja("Pretil_N", new Vector3(0f, yPretil, 9.1f), new Vector3(48.4f, 0.9f, 0.2f), t, capa, mat.paredExterior);
        CrearCaja("Pretil_S", new Vector3(0f, yPretil, -9.1f), new Vector3(48.4f, 0.9f, 0.2f), t, capa, mat.paredExterior);

        // Pórtico de ingreso frente a la escalera (dos columnas y alero), como la entrada real.
        CrearCaja("Portico_ColumnaO", new Vector3(-13.2f, AlturaPared * 0.5f, -10.4f), new Vector3(0.6f, AlturaPared, 0.6f), t, capa, mat.paredExterior);
        CrearCaja("Portico_ColumnaE", new Vector3(-7.8f, AlturaPared * 0.5f, -10.4f), new Vector3(0.6f, AlturaPared, 0.6f), t, capa, mat.paredExterior);
        CrearCaja("Portico_Alero", new Vector3(-10.5f, AlturaPared + 0.15f, -10.1f), new Vector3(6.6f, 0.3f, 2.4f), t, capa, mat.paredExterior);
        Rotulo(t, "FACULTAD DE INGENIERÍA EN CIENCIAS DE LA\nCOMPUTACIÓN Y TELECOMUNICACIONES - FICCT", new Vector3(-10.5f, AlturaPared + 0.15f, -11.32f), Quaternion.identity, 0.03f);
    }

    static GameObject Visual(Transform t, string nombre, Vector3 pos, Vector3 tam, Material m)
    {
        GameObject o = CrearCaja(nombre, pos, tam, t, 0, m);
        Object.DestroyImmediate(o.GetComponent<Collider>());
        return o;
    }

    // ---------------------------------------------------------------------
    // BARANDAS: vidrio + pasamanos metálico + parantes (el colisionador sigue siendo la caja original)
    // ---------------------------------------------------------------------

    static void BarandasRealistas(Transform raiz, PaletaMateriales mat)
    {
        if (matVidrio == null) PrepararMaterialesRealismo();
        List<Transform> barandas = new List<Transform>();
        foreach (Transform h in raiz.GetComponentsInChildren<Transform>(true))
        {
            string n = h.name;
            if ((n.StartsWith("Baranda") || n.Contains("_Bar")) && h.GetComponent<MeshRenderer>() != null)
                barandas.Add(h);
        }
        foreach (Transform b in barandas)
        {
            Renderer r = b.GetComponent<Renderer>();
            r.sharedMaterial = matVidrioBaranda;
            r.shadowCastingMode = ShadowCastingMode.Off;

            Vector3 tam = b.localScale;
            bool ejeX = tam.x >= tam.z;
            float largo = ejeX ? tam.x : tam.z;
            Vector3 eje = b.rotation * (ejeX ? Vector3.right : Vector3.forward);
            Vector3 arriba = b.rotation * Vector3.up;
            Transform padre = b.parent;

            GameObject pasamanos = CrearCaja($"{b.name}_Pasamanos", b.position + arriba * (tam.y * 0.5f + 0.03f),
                ejeX ? new Vector3(largo, 0.06f, 0.08f) : new Vector3(0.08f, 0.06f, largo), padre, 0, matPasamanos);
            Object.DestroyImmediate(pasamanos.GetComponent<Collider>());
            pasamanos.transform.rotation = b.rotation;
            pasamanos.isStatic = true;

            int n = Mathf.Max(1, Mathf.CeilToInt(largo / 1.2f));
            for (int i = 0; i <= n; i++)
            {
                float d = -largo * 0.5f + largo * i / n;
                GameObject p = CrearCaja($"{b.name}_Parante_{i}", b.position + eje * d, new Vector3(0.045f, tam.y, 0.045f), padre, 0, matPasamanos);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.rotation = b.rotation;
            }
        }
    }

    // ---------------------------------------------------------------------
    // FUEGO
    // ---------------------------------------------------------------------

    static void MejorarFuego(GameObject fuego, bool esGrande)
    {
        if (matLlama == null) PrepararMaterialesRealismo();
        Transform llamas = fuego.transform.Find("Llamas");
        if (llamas != null)
        {
            ParticleSystemRenderer pr = llamas.GetComponent<ParticleSystemRenderer>();
            if (pr != null) pr.sharedMaterial = matLlama;

            // Chispas que suben (hijas de las llamas: se encienden y apagan con ellas).
            GameObject ch = new GameObject("Chispas");
            ch.transform.SetParent(llamas, false);
            ch.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            ParticleSystem ps = ch.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.playOnAwake = false;
            m.loop = true;
            m.duration = 2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.1f));
            m.gravityModifier = -0.15f;
            m.maxParticles = esGrande ? 70 : 35;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = esGrande ? 28f : 14f;
            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.35f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            ParticleSystem.NoiseModule ruido = ps.noise;
            ruido.enabled = true;
            ruido.strength = 0.8f;
            ruido.frequency = 1.2f;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystemRenderer r = ch.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = matChispa;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1.5f;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // La luz del fuego proyecta sombras suaves (las paredes y muebles tapan el resplandor).
        Light luz = fuego.GetComponentInChildren<Light>(true);
        if (luz != null)
        {
            luz.shadows = LightShadows.Soft;
            luz.shadowStrength = 0.85f;
            luz.color = new Color(1f, 0.55f, 0.22f);
        }
    }
}

public static partial class ConstructorFICCT
{
    static Material matSilla, matPizarra, matTeclado;

    // Aula: pizarra blanca en la pared este, escritorio del docente y pupitres (mesa + silla) mirando a la pizarra.
    // Laboratorio: lo mismo pero con mesas largas y una computadora (monitor, teclado y CPU) por puesto.
    // Los muebles chocan con el jugador pero están en la capa Default: no cortan el NavMesh de las personas.
    static void AmueblarAula(Transform t, Ambiente a, float y, bool lab, PaletaMateriales mat, bool soloMateriales = false)
    {
        if (matVidrio == null) PrepararMaterialesRealismo();
        if (matSilla == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            matSilla = GuardarMaterial("Mat_SillaPlastico", lit, new Color(0.13f, 0.22f, 0.42f), 0.35f);
            matPizarra = GuardarMaterial("Mat_PizarraBlanca", lit, new Color(0.96f, 0.97f, 0.97f), 0.85f);
            matTeclado = GuardarMaterial("Mat_Teclado", lit, new Color(0.08f, 0.08f, 0.09f), 0.4f);
        }
        if (soloMateriales) return;
        string id = $"{a.nombre}_{y:0}";
        float s = a.norte ? 1f : -1f;
        float zc = s * 5.6f;
        float zIni = s * 3.5f, zFin = s * 8.4f;      // se deja libre la franja junto a la puerta
        float zMin = Mathf.Min(zIni, zFin), zMax = Mathf.Max(zIni, zFin);

        // Pizarra con marco y bandeja.
        float xp = a.x1 - 0.12f;
        float anchoPiz = Mathf.Min(3.2f, zMax - zMin);
        Mueble(t, $"Pizarra_{id}", new Vector3(xp, y + 1.5f, zc), new Vector3(0.03f, 1.2f, anchoPiz), matPizarra);
        Mueble(t, $"PizarraMarco_{id}", new Vector3(xp + 0.02f, y + 1.5f, zc), new Vector3(0.03f, 1.28f, anchoPiz + 0.08f), matMarco);
        Mueble(t, $"PizarraBandeja_{id}", new Vector3(xp - 0.05f, y + 0.88f, zc), new Vector3(0.1f, 0.03f, anchoPiz * 0.8f), matMarco);
        Rotulo(t, lab ? "LABORATORIO DE REDES" : "SIMULACRO DE EVACUACION\nFICCT 2026", new Vector3(xp - 0.03f, y + 1.75f, zc), Quaternion.Euler(0f, 90f, 0f), 0.022f);

        // Escritorio del docente.
        Mueble(t, $"EscritorioDocente_{id}", new Vector3(a.x1 - 1.3f, y + 0.38f, zc), new Vector3(0.7f, 0.76f, 1.4f), mat.mueble);
        Silla(t, $"SillaDocente_{id}", new Vector3(a.x1 - 0.75f, y, zc), 1f);

        // Puestos de estudiantes.
        float xIni = a.x0 + 0.9f, xFin = a.x1 - 2.4f;
        float pasoX = lab ? 1.5f : 1.2f;
        float pasoZ = lab ? 1.1f : 1.0f;
        int fila = 0;
        for (float x = xIni; x <= xFin + 0.01f; x += pasoX, fila++)
        {
            if (lab)
            {
                Mueble(t, $"MesaLab_{id}_{fila}", new Vector3(x + 0.25f, y + 0.74f, zc), new Vector3(0.75f, 0.04f, zMax - zMin), mat.mueble);
                Mueble(t, $"MesaLabPanel_{id}_{fila}", new Vector3(x + 0.6f, y + 0.37f, zc), new Vector3(0.04f, 0.72f, zMax - zMin - 0.1f), mat.mueble);
            }
            for (float z = zMin + 0.45f; z <= zMax - 0.4f; z += pasoZ)
            {
                Vector3 p = new Vector3(x, y, z);
                if (lab)
                {
                    Mueble(t, $"Monitor_{id}_{fila}_{z:0.0}", p + new Vector3(0.48f, 0.98f, 0f), new Vector3(0.04f, 0.34f, 0.52f), mat.pcPantalla);
                    Mueble(t, $"MonitorBase_{id}_{fila}_{z:0.0}", p + new Vector3(0.5f, 0.8f, 0f), new Vector3(0.12f, 0.08f, 0.14f), matTeclado);
                    Mueble(t, $"Teclado_{id}_{fila}_{z:0.0}", p + new Vector3(0.15f, 0.77f, 0f), new Vector3(0.16f, 0.02f, 0.44f), matTeclado);
                    Mueble(t, $"CPU_{id}_{fila}_{z:0.0}", p + new Vector3(0.42f, 0.22f, 0.32f), new Vector3(0.4f, 0.42f, 0.18f), matTeclado);
                }
                else
                {
                    Mueble(t, $"Pupitre_{id}_{fila}_{z:0.0}", p + new Vector3(0.2f, 0.72f, 0f), new Vector3(0.5f, 0.04f, 0.7f), mat.mueble);
                    Mueble(t, $"PupitrePanel_{id}_{fila}_{z:0.0}", p + new Vector3(0.43f, 0.36f, 0f), new Vector3(0.04f, 0.7f, 0.62f), matMarco);
                }
                Silla(t, $"Silla_{id}_{fila}_{z:0.0}", p + new Vector3(-0.25f, 0f, 0f), -1f);
            }
        }
    }

    // Silla de plástico: asiento, respaldo (del lado "lado") y pata central.
    static void Silla(Transform t, string nombre, Vector3 p, float lado)
    {
        Mueble(t, nombre + "_Asiento", p + new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.05f, 0.42f), matSilla);
        Mueble(t, nombre + "_Respaldo", p + new Vector3(lado * 0.2f, 0.75f, 0f), new Vector3(0.04f, 0.5f, 0.42f), matSilla);
        Mueble(t, nombre + "_Pata", p + new Vector3(0f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.06f), matMarco);
    }

    static GameObject Mueble(Transform t, string nombre, Vector3 pos, Vector3 tam, Material m)
    {
        return CrearCaja(nombre, pos, tam, t, 0, m);   // capa Default: colisiona con el jugador, no afecta el NavMesh
    }
}

public static partial class ConstructorFICCT
{
    // Oficinas, direcciones, decanatura, salas de reuniones/docentes y biblioteca.
    static void AmueblarRecinto(Transform t, Ambiente a, float y, PaletaMateriales mat)
    {
        string n = a.nombre;
        if (n.StartsWith("Aula") || n == "LAB REDES" || n == "Baño" || n == "Zona de descanso" || n == "CPD") return;
        if (matSilla == null) AmueblarAula(null, a, y, false, mat, soloMateriales: true);

        string id = $"{n}_{a.x0:0.0}_{y:0}";
        float s = a.norte ? 1f : -1f;
        float w = a.x1 - a.x0, cx = (a.x0 + a.x1) * 0.5f;

        if (n == "Biblioteca")
        {
            // Estanterías contra el fondo y en dos filas, y mesas de lectura con 4 sillas cada una.
            for (int i = 0; i < 3; i++)
            {
                float ex = a.x0 + 2.6f + i * 4.6f;
                Mueble(t, $"Estante_{id}_{i}", new Vector3(ex, y + 1.0f, s * 8.55f), new Vector3(4f, 2.0f, 0.45f), mat.mueble);
                Libros(t, $"Libros_{id}_{i}", new Vector3(ex, y, s * 8.3f), 4f, mat);
            }
            for (int i = 0; i < 2; i++)
            {
                float ex = a.x1 - 1.4f - i * 1.6f;
                Mueble(t, $"EstanteFila_{id}_{i}", new Vector3(ex, y + 0.9f, s * 6.3f), new Vector3(0.45f, 1.8f, 3.2f), mat.mueble);
            }
            for (int i = 0; i < 4; i++)
            {
                float mx = a.x0 + 1.8f + i * 2.4f;
                Mesa(t, $"MesaLectura_{id}_{i}", new Vector3(mx, y, s * 5.2f), new Vector3(1.6f, 0.76f, 0.9f), mat);
                for (int k = 0; k < 2; k++)
                {
                    float sx = mx + (k == 0 ? -0.4f : 0.4f);
                    SillaZ(t, $"SillaLect_{id}_{i}_{k}A", new Vector3(sx, y, s * 5.2f - 0.75f), -1f);
                    SillaZ(t, $"SillaLect_{id}_{i}_{k}B", new Vector3(sx, y, s * 5.2f + 0.75f), 1f);
                }
            }
            return;
        }

        if (n == "Sala de Reuniones" || n == "Sala de Docentes")
        {
            // Mesa larga con sillas a ambos lados.
            float largo = Mathf.Min(w - 1.8f, 4.2f);
            float tz = s * 5.8f;
            Mesa(t, $"MesaReunion_{id}", new Vector3(cx, y, tz), new Vector3(largo, 0.76f, 1.1f), mat);
            for (float sx = cx - largo * 0.5f + 0.4f; sx <= cx + largo * 0.5f - 0.35f; sx += 0.8f)
            {
                SillaZ(t, $"SillaReu_{id}_{sx:0.0}A", new Vector3(sx, y, tz - 0.85f), -1f);
                SillaZ(t, $"SillaReu_{id}_{sx:0.0}B", new Vector3(sx, y, tz + 0.85f), 1f);
            }
            Mueble(t, $"Armario_{id}", new Vector3(a.x0 + 0.35f, y + 0.9f, s * 8.3f), new Vector3(0.5f, 1.8f, 1.0f), mat.mueble);
            return;
        }

        // Oficina: escritorio con computadora al fondo, silla del funcionario, sillas de visita y archivador.
        float anchoEsc = Mathf.Clamp(w - 0.6f, 0.9f, 1.5f);
        float dz = s * 7.4f;
        Mesa(t, $"Escritorio_{id}", new Vector3(cx, y, dz), new Vector3(anchoEsc, 0.75f, 0.7f), mat);
        Mueble(t, $"MonitorOf_{id}", new Vector3(cx, y + 0.98f, dz + s * 0.15f), new Vector3(0.5f, 0.32f, 0.04f), mat.pcPantalla);
        Mueble(t, $"TecladoOf_{id}", new Vector3(cx, y + 0.77f, dz - s * 0.12f), new Vector3(0.42f, 0.02f, 0.15f), matTeclado);
        SillaZ(t, $"SillaFunc_{id}", new Vector3(cx, y, dz + s * 0.75f), s);
        if (w > 2.4f)
        {
            SillaZ(t, $"SillaVisitaA_{id}", new Vector3(cx - 0.55f, y, dz - s * 0.95f), -s);
            SillaZ(t, $"SillaVisitaB_{id}", new Vector3(cx + 0.55f, y, dz - s * 0.95f), -s);
            Mueble(t, $"Archivador_{id}", new Vector3(a.x0 + 0.35f, y + 0.65f, s * 5.0f), new Vector3(0.5f, 1.3f, 0.9f), matMarco);
        }
        else
        {
            SillaZ(t, $"SillaVisita_{id}", new Vector3(cx, y, dz - s * 0.95f), -s);
        }
    }

    // Mesa con tablero y cuatro patas.
    static void Mesa(Transform t, string nombre, Vector3 p, Vector3 tam, PaletaMateriales mat)
    {
        Mueble(t, nombre + "_Tablero", p + new Vector3(0f, tam.y - 0.025f, 0f), new Vector3(tam.x, 0.05f, tam.z), mat.mueble);
        float hx = tam.x * 0.5f - 0.06f, hz = tam.z * 0.5f - 0.06f;
        for (int i = 0; i < 4; i++)
        {
            float px = (i % 2 == 0) ? -hx : hx, pz = (i < 2) ? -hz : hz;
            GameObject pata = Mueble(t, $"{nombre}_Pata{i}", p + new Vector3(px, (tam.y - 0.05f) * 0.5f, pz), new Vector3(0.05f, tam.y - 0.05f, 0.05f), matMarco);
            Object.DestroyImmediate(pata.GetComponent<Collider>());
        }
        // Un solo colisionador para toda la mesa.
        GameObject col = new GameObject(nombre + "_Colision");
        col.transform.SetParent(t, false);
        col.transform.position = p + new Vector3(0f, tam.y * 0.5f, 0f);
        col.AddComponent<BoxCollider>().size = tam;
        col.isStatic = true;
    }

    // Silla orientada en Z: el respaldo queda del lado "ladoZ" (+1 norte, -1 sur).
    static void SillaZ(Transform t, string nombre, Vector3 p, float ladoZ)
    {
        Mueble(t, nombre + "_Asiento", p + new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.05f, 0.42f), matSilla);
        Mueble(t, nombre + "_Respaldo", p + new Vector3(0f, 0.75f, ladoZ * 0.2f), new Vector3(0.42f, 0.5f, 0.04f), matSilla);
        GameObject pata = Mueble(t, nombre + "_Pata", p + new Vector3(0f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.06f), matMarco);
        Object.DestroyImmediate(pata.GetComponent<Collider>());
    }

    // Lomos de libros de colores en 4 estantes.
    static void Libros(Transform t, string nombre, Vector3 p, float largo, PaletaMateriales mat)
    {
        Material[] colores = { matSilla, mat.puerta, mat.puntoEncuentro, mat.mueble, matTeclado };
        for (int fila = 0; fila < 4; fila++)
        {
            float y = 0.25f + fila * 0.45f;
            int i = 0;
            for (float x = -largo * 0.5f + 0.15f; x < largo * 0.5f - 0.15f; x += 0.32f, i++)
            {
                GameObject l = Mueble(t, $"{nombre}_{fila}_{i}", p + new Vector3(x, y + 0.14f, 0f), new Vector3(0.28f, 0.28f, 0.2f), colores[(i + fila * 3) % colores.Length]);
                Object.DestroyImmediate(l.GetComponent<Collider>());
            }
        }
    }
}

public static partial class ConstructorFICCT
{
    static void ParteExtintor(Transform padre, string nombre, PrimitiveType tipo, Vector3 pos, Vector3 escala, Material m, Vector3 rot)
    {
        GameObject o = GameObject.CreatePrimitive(tipo);
        o.name = nombre;
        o.transform.SetParent(padre, false);
        o.transform.localPosition = pos;
        o.transform.localRotation = Quaternion.Euler(rot);
        o.transform.localScale = escala;
        Object.DestroyImmediate(o.GetComponent<Collider>());
        o.GetComponent<Renderer>().sharedMaterial = m;
        o.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
