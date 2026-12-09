using Unity.AI.Navigation;
using UnityEngine;

// Subclase de NavMeshSurface con orden de ejecución temprano para registrar
// el NavMeshData antes que los agentes y scripts del simulacro al cargar la escena.
[DefaultExecutionOrder(-1000)]
public class SuperficieNavMeshTemprana : NavMeshSurface
{
    void Awake()
    {
        if (enabled && navMeshData != null)
        {
            AddData();
        }
    }
}
