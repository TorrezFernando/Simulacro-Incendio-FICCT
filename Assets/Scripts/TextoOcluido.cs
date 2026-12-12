using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Al cargar cada escena cambia el material de todos los TextMesh (carteles de aulas, salidas, etc.)
// por uno que respeta la profundidad, para que no se vean a través de las paredes.
public static class TextoOcluido
{
    static readonly Dictionary<Font, Material> materiales = new Dictionary<Font, Material>();
    static bool suscrito;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        if (!suscrito)
        {
            suscrito = true;
            SceneManager.sceneLoaded += (escena, modo) => Aplicar();
            Font.textureRebuilt += AlReconstruirFuente;
        }
        Aplicar();
    }

    static void Aplicar()
    {
        Shader shader = Shader.Find("FICCT/TextoConProfundidad");
        if (shader == null)
        {
            return;
        }
        foreach (TextMesh tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
        {
            Font fuente = tm.font;
            MeshRenderer r = tm.GetComponent<MeshRenderer>();
            if (fuente == null || r == null || fuente.material == null)
            {
                continue;
            }
            if (!materiales.TryGetValue(fuente, out Material mat) || mat == null)
            {
                mat = new Material(shader) { name = "TextoConProfundidad_" + fuente.name };
                mat.mainTexture = fuente.material.mainTexture;
                materiales[fuente] = mat;
            }
            r.sharedMaterial = mat;
        }
    }

    static void AlReconstruirFuente(Font fuente)
    {
        if (fuente != null && materiales.TryGetValue(fuente, out Material mat) && mat != null)
        {
            mat.mainTexture = fuente.material.mainTexture;
        }
    }
}
