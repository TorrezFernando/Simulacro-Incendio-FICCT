using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Compila el ejecutable Windows x64 en Build/Simulacro.exe.
public static class BuildJuego
{
    const string RutaEscenaFICCT = "Assets/Scenes/FICCT.unity";
    const string RutaEjecutable = "Build/Simulacro.exe";

    [MenuItem("FICCT/Build Windows x64")]
    public static void Windows()
    {
        if (!File.Exists(RutaEscenaFICCT))
        {
            ConstructorFICCT.Construir();
        }

        string carpetaSalida = Path.GetDirectoryName(RutaEjecutable);
        if (!string.IsNullOrEmpty(carpetaSalida) && !Directory.Exists(carpetaSalida))
        {
            Directory.CreateDirectory(carpetaSalida);
        }

        BuildPlayerOptions opciones = new BuildPlayerOptions
        {
            scenes = new[] { RutaEscenaFICCT },
            locationPathName = RutaEjecutable,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport reporte = BuildPipeline.BuildPlayer(opciones);
        if (reporte.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[BuildJuego] Error al compilar ({reporte.summary.result}). Errores: {reporte.summary.totalErrors}");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
            return;
        }

        Debug.Log($"[BuildJuego] Build Windows x64 generado en {RutaEjecutable} ({reporte.summary.totalSize / (1024f * 1024f):F1} MB).");
    }
}
