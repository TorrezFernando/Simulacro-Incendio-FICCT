using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Genera los materiales compartidos URP/Lit de skins (piel, ropa, cabello, calzado)
// y los prefabs Assets/Prefabs/Persona_Hombre.prefab y Assets/Prefabs/Persona_Mujer.prefab
// conservando todos los componentes y referencias del prefab Persona original sin modificarlo.
public static class GeneradorPersonasFICCT
{
    public const string RutaPrefabBase = "Assets/Prefabs/Persona.prefab";
    public const string RutaPrefabHombre = "Assets/Prefabs/Persona_Hombre.prefab";
    public const string RutaPrefabMujer = "Assets/Prefabs/Persona_Mujer.prefab";
    public const string CarpetaMaterialesPersonas = "Assets/Materials/FICCT/Personas";
    public const int SemillaFija = 20260409;

    public struct PaletaPersonas
    {
        public Material[] pieles;
        public Material[] ropas;
        public Material[] cabellos;
        public Material calzado;
        public Material chalecoAyuda;
    }

    static readonly Color[] TonosPiel =
    {
        new Color(0.96f, 0.84f, 0.74f),
        new Color(0.90f, 0.74f, 0.60f),
        new Color(0.81f, 0.62f, 0.46f),
        new Color(0.68f, 0.48f, 0.34f),
        new Color(0.52f, 0.35f, 0.24f),
        new Color(0.36f, 0.23f, 0.16f)
    };

    static readonly Color[] ColoresRopa =
    {
        new Color(0.18f, 0.38f, 0.68f), // azul universitario
        new Color(0.68f, 0.18f, 0.22f), // guindo
        new Color(0.18f, 0.52f, 0.34f), // verde bosque
        new Color(0.82f, 0.76f, 0.62f), // beige
        new Color(0.48f, 0.28f, 0.58f), // morado
        new Color(0.22f, 0.56f, 0.64f), // turquesa
        new Color(0.76f, 0.60f, 0.18f), // ocre
        new Color(0.24f, 0.26f, 0.30f)  // gris carbón
    };

    static readonly Color[] ColoresCabello =
    {
        new Color(0.10f, 0.09f, 0.09f), // negro
        new Color(0.28f, 0.17f, 0.10f), // castaño oscuro
        new Color(0.48f, 0.32f, 0.18f), // castaño claro
        new Color(0.76f, 0.62f, 0.32f), // rubio
        new Color(0.58f, 0.24f, 0.14f)  // cobrizo
    };

    [MenuItem("FICCT/Generar prefabs de personas")]
    public static void GenerarDesdeMenu()
    {
        PrepararPrefabsYMateriales(null, out _, out _);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[GeneradorPersonasFICCT] Prefabs generados: {RutaPrefabHombre} y {RutaPrefabMujer}.");
    }

    public static PaletaPersonas PrepararPrefabsYMateriales(Material matChaleco, out GameObject prefabHombre, out GameObject prefabMujer)
    {
        AsegurarCarpeta("Assets/Prefabs");
        AsegurarCarpeta(CarpetaMaterialesPersonas);

        PaletaPersonas paleta = CrearPaletaMateriales(matChaleco);
        GameObject prefabBase = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabBase);

        prefabHombre = GenerarPrefabVariante(prefabBase, RutaPrefabHombre, false, paleta);
        prefabMujer = GenerarPrefabVariante(prefabBase, RutaPrefabMujer, true, paleta);

        return paleta;
    }

    // Asigna de forma determinista tono de piel, ropa superior, ropa inferior y cabello a una instancia.
    public static void AplicarVariacion(GameObject persona, System.Random rng, PaletaPersonas paleta)
    {
        if (persona == null || rng == null || paleta.pieles == null || paleta.ropas == null || paleta.cabellos == null)
        {
            return;
        }

        Material piel = paleta.pieles[rng.Next(paleta.pieles.Length)];
        int idxSup = rng.Next(paleta.ropas.Length);
        int idxInf = (idxSup + 1 + rng.Next(paleta.ropas.Length - 1)) % paleta.ropas.Length;
        Material ropaSup = paleta.ropas[idxSup];
        Material ropaInf = paleta.ropas[idxInf];
        Material cabello = paleta.cabellos[rng.Next(paleta.cabellos.Length)];

        Renderer[] renderers = persona.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            switch (r.gameObject.name)
            {
                case "Cabeza":
                case "Nariz":
                case "Cuello":
                case "Antebrazo":
                case "Mano":
                case "PiernaPiel":
                    r.sharedMaterial = piel;
                    break;
                case "Torso":
                case "Manga":
                    r.sharedMaterial = ropaSup;
                    break;
                case "Cadera":
                case "PiernaRopa":
                case "Falda":
                    r.sharedMaterial = ropaInf;
                    break;
                case "Cabello":
                case "CabelloTrasero":
                case "CabelloLargo":
                case "CabelloIzq":
                case "CabelloDer":
                case "CejaIzq":
                case "CejaDer":
                    r.sharedMaterial = cabello;
                    break;
                case "Zapato":
                case "OjoIzq":
                case "OjoDer":
                case "Boca":
                    r.sharedMaterial = paleta.calzado;
                    break;
            }
        }
    }

    // Activa el hijo Chaleco de las personas necesitadas en lugar de pintar el primer Renderer.
    public static void ActivarChaleco(GameObject persona, Material matChaleco)
    {
        if (persona == null)
        {
            return;
        }

        Transform[] hijos = persona.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < hijos.Length; i++)
        {
            if (hijos[i].name == "Chaleco")
            {
                hijos[i].gameObject.SetActive(true);
                if (matChaleco != null && hijos[i].TryGetComponent(out Renderer r))
                {
                    r.sharedMaterial = matChaleco;
                }
                return;
            }
        }

        // Respaldo si alguna instancia no proviene de los prefabs hombre/mujer.
        Transform padre = persona.transform.Find("Cuerpo") ?? persona.transform;
        GameObject chaleco = CrearParte(PrimitiveType.Cube, "Chaleco", padre,
            new Vector3(0f, 1.14f, 0f), new Vector3(0.44f, 0.44f, 0.25f), matChaleco);
        chaleco.SetActive(true);
    }

    static PaletaPersonas CrearPaletaMateriales(Material matChaleco)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material[] pieles = new Material[TonosPiel.Length];
        for (int i = 0; i < TonosPiel.Length; i++)
        {
            pieles[i] = GuardarMaterial($"Mat_Piel_{i + 1:00}", lit, TonosPiel[i], 0.18f);
        }

        Material[] ropas = new Material[ColoresRopa.Length];
        for (int i = 0; i < ColoresRopa.Length; i++)
        {
            ropas[i] = GuardarMaterial($"Mat_Ropa_{i + 1:00}", lit, ColoresRopa[i], 0.15f);
        }

        Material[] cabellos = new Material[ColoresCabello.Length];
        for (int i = 0; i < ColoresCabello.Length; i++)
        {
            cabellos[i] = GuardarMaterial($"Mat_Cabello_{i + 1:00}", lit, ColoresCabello[i], 0.25f);
        }

        Material calzado = GuardarMaterial("Mat_Calzado", lit, new Color(0.12f, 0.12f, 0.14f), 0.25f);

        if (matChaleco == null)
        {
            matChaleco = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FICCT/Mat_ChalecoAyuda.mat")
                ?? GuardarMaterial("Mat_ChalecoAyuda", lit, new Color(0.95f, 0.5f, 0.05f), 0.25f);
        }

        return new PaletaPersonas
        {
            pieles = pieles,
            ropas = ropas,
            cabellos = cabellos,
            calzado = calzado,
            chalecoAyuda = matChaleco
        };
    }

    static GameObject GenerarPrefabVariante(GameObject prefabBase, string rutaDestino, bool esMujer, PaletaPersonas paleta)
    {
        GameObject raiz = new GameObject(esMujer ? "Persona_Mujer" : "Persona_Hombre");
        raiz.layer = prefabBase != null ? prefabBase.layer : 0;
        if (prefabBase != null)
        {
            raiz.tag = prefabBase.tag;
        }

        // Conserva NavMeshAgent y PersonaEvacuando del prefab Persona original.
        NavMeshAgent agente = raiz.AddComponent<NavMeshAgent>();
        if (prefabBase != null && prefabBase.TryGetComponent(out NavMeshAgent baseAgente))
        {
            EditorUtility.CopySerialized(baseAgente, agente);
        }
        else
        {
            agente.radius = 0.3f;
            agente.height = 1.8f;
            agente.speed = 4.5f;
            agente.acceleration = 12f;
            agente.angularSpeed = 360f;
            agente.stoppingDistance = 0.5f;
            agente.avoidancePriority = 50;
            agente.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }
        agente.radius = 0.3f;
        agente.height = 1.8f;

        PersonaEvacuando ev = raiz.AddComponent<PersonaEvacuando>();
        if (prefabBase != null && prefabBase.TryGetComponent(out PersonaEvacuando baseEv))
        {
            EditorUtility.CopySerialized(baseEv, ev);
        }

        if (prefabBase != null && prefabBase.TryGetComponent(out ActividadPersona baseAct))
        {
            ActividadPersona act = raiz.AddComponent<ActividadPersona>();
            EditorUtility.CopySerialized(baseAct, act);
        }

        // Collider único en la raíz a escala real (1,1,1) + Rigidbody kinematic para triggers de puertas.
        CapsuleCollider capsula = raiz.AddComponent<CapsuleCollider>();
        capsula.isTrigger = false;
        capsula.radius = 0.3f;
        capsula.height = 1.8f;
        capsula.center = new Vector3(0f, 0.9f, 0f);
        capsula.direction = 1;

        Rigidbody rb = raiz.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        // Contenedor visual Cuerpo (sin colliders en hijos).
        GameObject cuerpo = new GameObject("Cuerpo");
        cuerpo.transform.SetParent(raiz.transform, false);
        cuerpo.transform.localPosition = Vector3.zero;
        cuerpo.transform.localRotation = Quaternion.identity;
        cuerpo.transform.localScale = Vector3.one;

        Material pielDef = paleta.pieles[esMujer ? 2 : 1];
        Material ropaSupDef = paleta.ropas[esMujer ? 1 : 0];
        Material ropaInfDef = paleta.ropas[7];
        Material cabelloDef = paleta.cabellos[esMujer ? 0 : 1];

        Transform brazoIzq;
        Transform brazoDer;
        Transform piernaIzq;
        Transform piernaDer;

        if (esMujer)
        {
            ConstruirCuerpoMujer(cuerpo.transform, pielDef, ropaSupDef, ropaInfDef, cabelloDef,
                paleta.calzado, paleta.chalecoAyuda, out brazoIzq, out brazoDer, out piernaIzq, out piernaDer);
        }
        else
        {
            ConstruirCuerpoHombre(cuerpo.transform, pielDef, ropaSupDef, ropaInfDef, cabelloDef,
                paleta.calzado, paleta.chalecoAyuda, out brazoIzq, out brazoDer, out piernaIzq, out piernaDer);
        }

        AsignarObjeto(ev, "cuerpo", cuerpo.transform);

        AnimacionCaminar anim = raiz.AddComponent<AnimacionCaminar>();
        AsignarObjeto(anim, "brazoIzquierdo", brazoIzq);
        AsignarObjeto(anim, "brazoDerecho", brazoDer);
        AsignarObjeto(anim, "piernaIzquierda", piernaIzq);
        AsignarObjeto(anim, "piernaDerecha", piernaDer);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(raiz, rutaDestino);
        Object.DestroyImmediate(raiz);
        return prefab;
    }

    static void ConstruirCuerpoHombre(Transform cuerpo, Material piel, Material ropaSup, Material ropaInf,
        Material cabello, Material calzado, Material chalecoMat,
        out Transform brazoIzq, out Transform brazoDer, out Transform piernaIzq, out Transform piernaDer)
    {
        // Piernas con pantalón y calzado (pies en y = 0, caderas en y = 0.82).
        piernaIzq = CrearPivote("PiernaIzq", cuerpo, new Vector3(-0.10f, 0.82f, 0f));
        CrearParte(PrimitiveType.Cylinder, "PiernaRopa", piernaIzq, new Vector3(0f, -0.365f, 0f), new Vector3(0.135f, 0.365f, 0.135f), ropaInf);
        CrearParte(PrimitiveType.Cube, "Zapato", piernaIzq, new Vector3(0f, -0.775f, 0.045f), new Vector3(0.125f, 0.09f, 0.23f), calzado);

        piernaDer = CrearPivote("PiernaDer", cuerpo, new Vector3(0.10f, 0.82f, 0f));
        CrearParte(PrimitiveType.Cylinder, "PiernaRopa", piernaDer, new Vector3(0f, -0.365f, 0f), new Vector3(0.135f, 0.365f, 0.135f), ropaInf);
        CrearParte(PrimitiveType.Cube, "Zapato", piernaDer, new Vector3(0f, -0.775f, 0.045f), new Vector3(0.125f, 0.09f, 0.23f), calzado);

        // Cadera, torso y chaleco naranja (oculto por defecto).
        CrearParte(PrimitiveType.Capsule, "Cadera", cuerpo, new Vector3(0f, 0.86f, 0f), new Vector3(0.37f, 0.09f, 0.21f), ropaInf);
        CrearParte(PrimitiveType.Capsule, "Torso", cuerpo, new Vector3(0f, 1.15f, 0f), new Vector3(0.41f, 0.29f, 0.23f), ropaSup);

        GameObject chaleco = CrearParte(PrimitiveType.Capsule, "Chaleco", cuerpo, new Vector3(0f, 1.13f, 0f), new Vector3(0.44f, 0.25f, 0.26f), chalecoMat);
        chaleco.SetActive(false);

        // Brazos con pivote en los hombros.
        brazoIzq = CrearPivote("BrazoIzq", cuerpo, new Vector3(-0.265f, 1.38f, 0f));
        CrearParte(PrimitiveType.Cylinder, "Manga", brazoIzq, new Vector3(0f, -0.12f, 0f), new Vector3(0.12f, 0.12f, 0.12f), ropaSup);
        CrearParte(PrimitiveType.Cylinder, "Antebrazo", brazoIzq, new Vector3(0f, -0.38f, 0f), new Vector3(0.095f, 0.15f, 0.095f), piel);
        CrearParte(PrimitiveType.Sphere, "Mano", brazoIzq, new Vector3(0f, -0.555f, 0f), new Vector3(0.09f, 0.09f, 0.09f), piel);

        brazoDer = CrearPivote("BrazoDer", cuerpo, new Vector3(0.265f, 1.38f, 0f));
        CrearParte(PrimitiveType.Cylinder, "Manga", brazoDer, new Vector3(0f, -0.12f, 0f), new Vector3(0.12f, 0.12f, 0.12f), ropaSup);
        CrearParte(PrimitiveType.Cylinder, "Antebrazo", brazoDer, new Vector3(0f, -0.38f, 0f), new Vector3(0.095f, 0.15f, 0.095f), piel);
        CrearParte(PrimitiveType.Sphere, "Mano", brazoDer, new Vector3(0f, -0.555f, 0f), new Vector3(0.09f, 0.09f, 0.09f), piel);

        // Cuello, cabeza, ojos y cabello corto (altura total ~1.75 m).
        CrearParte(PrimitiveType.Cylinder, "Cuello", cuerpo, new Vector3(0f, 1.45f, 0f), new Vector3(0.11f, 0.05f, 0.11f), piel);
        CrearParte(PrimitiveType.Sphere, "Cabeza", cuerpo, new Vector3(0f, 1.60f, 0f), new Vector3(0.24f, 0.26f, 0.24f), piel);
        CrearParte(PrimitiveType.Sphere, "Cabello", cuerpo, new Vector3(0f, 1.645f, -0.015f), new Vector3(0.255f, 0.21f, 0.255f), cabello);
        CrearParte(PrimitiveType.Cube, "CabelloTrasero", cuerpo, new Vector3(0f, 1.59f, -0.065f), new Vector3(0.22f, 0.16f, 0.13f), cabello);
        CrearParte(PrimitiveType.Sphere, "OjoIzq", cuerpo, new Vector3(-0.045f, 1.615f, 0.112f), new Vector3(0.025f, 0.025f, 0.02f), calzado);
        CrearParte(PrimitiveType.Sphere, "OjoDer", cuerpo, new Vector3(0.045f, 1.615f, 0.112f), new Vector3(0.025f, 0.025f, 0.02f), calzado);
        CrearParte(PrimitiveType.Cube, "CejaIzq", cuerpo, new Vector3(-0.046f, 1.645f, 0.11f), new Vector3(0.05f, 0.012f, 0.02f), cabello);
        CrearParte(PrimitiveType.Cube, "CejaDer", cuerpo, new Vector3(0.046f, 1.645f, 0.11f), new Vector3(0.05f, 0.012f, 0.02f), cabello);
        CrearParte(PrimitiveType.Sphere, "Nariz", cuerpo, new Vector3(0f, 1.59f, 0.118f), new Vector3(0.03f, 0.045f, 0.035f), piel);
        CrearParte(PrimitiveType.Cube, "Boca", cuerpo, new Vector3(0f, 1.552f, 0.106f), new Vector3(0.055f, 0.012f, 0.02f), calzado);
    }

    static void ConstruirCuerpoMujer(Transform cuerpo, Material piel, Material ropaSup, Material ropaInf,
        Material cabello, Material calzado, Material chalecoMat,
        out Transform brazoIzq, out Transform brazoDer, out Transform piernaIzq, out Transform piernaDer)
    {
        // Piernas y calzado (pies en y = 0, caderas en y = 0.80).
        piernaIzq = CrearPivote("PiernaIzq", cuerpo, new Vector3(-0.088f, 0.80f, 0f));
        CrearParte(PrimitiveType.Cylinder, "PiernaPiel", piernaIzq, new Vector3(0f, -0.355f, 0f), new Vector3(0.115f, 0.355f, 0.115f), piel);
        CrearParte(PrimitiveType.Cube, "Zapato", piernaIzq, new Vector3(0f, -0.755f, 0.04f), new Vector3(0.11f, 0.09f, 0.21f), calzado);

        piernaDer = CrearPivote("PiernaDer", cuerpo, new Vector3(0.088f, 0.80f, 0f));
        CrearParte(PrimitiveType.Cylinder, "PiernaPiel", piernaDer, new Vector3(0f, -0.355f, 0f), new Vector3(0.115f, 0.355f, 0.115f), piel);
        CrearParte(PrimitiveType.Cube, "Zapato", piernaDer, new Vector3(0f, -0.755f, 0.04f), new Vector3(0.11f, 0.09f, 0.21f), calzado);

        // Falda, torso y chaleco naranja (oculto por defecto).
        CrearParte(PrimitiveType.Cylinder, "Falda", cuerpo, new Vector3(0f, 0.72f, 0f), new Vector3(0.36f, 0.16f, 0.27f), ropaInf);
        CrearParte(PrimitiveType.Capsule, "Torso", cuerpo, new Vector3(0f, 1.13f, 0f), new Vector3(0.34f, 0.28f, 0.21f), ropaSup);

        GameObject chaleco = CrearParte(PrimitiveType.Capsule, "Chaleco", cuerpo, new Vector3(0f, 1.11f, 0f), new Vector3(0.37f, 0.24f, 0.24f), chalecoMat);
        chaleco.SetActive(false);

        // Brazos con pivote en los hombros.
        brazoIzq = CrearPivote("BrazoIzq", cuerpo, new Vector3(-0.22f, 1.35f, 0f));
        CrearParte(PrimitiveType.Cylinder, "Manga", brazoIzq, new Vector3(0f, -0.095f, 0f), new Vector3(0.10f, 0.095f, 0.10f), ropaSup);
        CrearParte(PrimitiveType.Cylinder, "Antebrazo", brazoIzq, new Vector3(0f, -0.34f, 0f), new Vector3(0.082f, 0.155f, 0.082f), piel);
        CrearParte(PrimitiveType.Sphere, "Mano", brazoIzq, new Vector3(0f, -0.515f, 0f), new Vector3(0.08f, 0.08f, 0.08f), piel);

        brazoDer = CrearPivote("BrazoDer", cuerpo, new Vector3(0.22f, 1.35f, 0f));
        CrearParte(PrimitiveType.Cylinder, "Manga", brazoDer, new Vector3(0f, -0.095f, 0f), new Vector3(0.10f, 0.095f, 0.10f), ropaSup);
        CrearParte(PrimitiveType.Cylinder, "Antebrazo", brazoDer, new Vector3(0f, -0.34f, 0f), new Vector3(0.082f, 0.155f, 0.082f), piel);
        CrearParte(PrimitiveType.Sphere, "Mano", brazoDer, new Vector3(0f, -0.515f, 0f), new Vector3(0.08f, 0.08f, 0.08f), piel);

        // Cuello, cabeza, ojos y cabello largo (altura total ~1.73 m).
        CrearParte(PrimitiveType.Cylinder, "Cuello", cuerpo, new Vector3(0f, 1.43f, 0f), new Vector3(0.095f, 0.05f, 0.095f), piel);
        CrearParte(PrimitiveType.Sphere, "Cabeza", cuerpo, new Vector3(0f, 1.58f, 0f), new Vector3(0.23f, 0.25f, 0.23f), piel);
        CrearParte(PrimitiveType.Sphere, "Cabello", cuerpo, new Vector3(0f, 1.625f, -0.012f), new Vector3(0.25f, 0.21f, 0.25f), cabello);
        CrearParte(PrimitiveType.Cube, "CabelloLargo", cuerpo, new Vector3(0f, 1.38f, -0.115f), new Vector3(0.25f, 0.44f, 0.08f), cabello);
        CrearParte(PrimitiveType.Cube, "CabelloIzq", cuerpo, new Vector3(-0.115f, 1.47f, -0.01f), new Vector3(0.055f, 0.28f, 0.11f), cabello);
        CrearParte(PrimitiveType.Cube, "CabelloDer", cuerpo, new Vector3(0.115f, 1.47f, -0.01f), new Vector3(0.055f, 0.28f, 0.11f), cabello);
        CrearParte(PrimitiveType.Sphere, "OjoIzq", cuerpo, new Vector3(-0.042f, 1.595f, 0.108f), new Vector3(0.024f, 0.024f, 0.02f), calzado);
        CrearParte(PrimitiveType.Sphere, "OjoDer", cuerpo, new Vector3(0.042f, 1.595f, 0.108f), new Vector3(0.024f, 0.024f, 0.02f), calzado);
        CrearParte(PrimitiveType.Cube, "CejaIzq", cuerpo, new Vector3(-0.043f, 1.622f, 0.106f), new Vector3(0.045f, 0.01f, 0.02f), cabello);
        CrearParte(PrimitiveType.Cube, "CejaDer", cuerpo, new Vector3(0.043f, 1.622f, 0.106f), new Vector3(0.045f, 0.01f, 0.02f), cabello);
        CrearParte(PrimitiveType.Sphere, "Nariz", cuerpo, new Vector3(0f, 1.57f, 0.113f), new Vector3(0.027f, 0.04f, 0.032f), piel);
        CrearParte(PrimitiveType.Cube, "Boca", cuerpo, new Vector3(0f, 1.535f, 0.102f), new Vector3(0.05f, 0.012f, 0.02f), calzado);
    }

    static Transform CrearPivote(string nombre, Transform padre, Vector3 posLocal)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.localPosition = posLocal;
        return obj.transform;
    }

    static GameObject CrearParte(PrimitiveType tipo, string nombre, Transform padre, Vector3 posLocal, Vector3 escala, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(tipo);
        obj.name = nombre;
        obj.transform.SetParent(padre, false);
        obj.transform.localPosition = posLocal;
        obj.transform.localScale = escala;

        Collider col = obj.GetComponent<Collider>();
        if (col != null)
        {
            Object.DestroyImmediate(col);
        }

        if (mat != null)
        {
            obj.GetComponent<Renderer>().sharedMaterial = mat;
        }
        return obj;
    }

    static Material GuardarMaterial(string nombre, Shader shader, Color color, float suavidad)
    {
        string ruta = $"{CarpetaMaterialesPersonas}/{nombre}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        else
        {
            mat.shader = shader;
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", suavidad);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void AsegurarCarpeta(string rutaAssets)
    {
        if (AssetDatabase.IsValidFolder(rutaAssets))
        {
            return;
        }
        string[] partes = rutaAssets.Split('/');
        string actual = partes[0];
        for (int i = 1; i < partes.Length; i++)
        {
            string siguiente = $"{actual}/{partes[i]}";
            if (!AssetDatabase.IsValidFolder(siguiente))
            {
                AssetDatabase.CreateFolder(actual, partes[i]);
            }
            actual = siguiente;
        }
    }

    static void AsignarObjeto(Object objetivo, string propiedad, Object valor)
    {
        SerializedObject so = new SerializedObject(objetivo);
        SerializedProperty sp = so.FindProperty(propiedad);
        if (sp != null)
        {
            sp.objectReferenceValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
