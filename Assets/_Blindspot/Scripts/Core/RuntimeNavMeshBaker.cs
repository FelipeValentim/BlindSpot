using Unity.AI.Navigation;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Rede de segurança: se a NavMeshSurface da arena não tiver dados assados,
    /// gera a NavMesh em tempo de execução (arena pequena = poucos milissegundos).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(NavMeshSurface))]
    public class RuntimeNavMeshBaker : MonoBehaviour
    {
        void Awake()
        {
            var surface = GetComponent<NavMeshSurface>();
            if (surface.navMeshData == null) surface.BuildNavMesh();
        }
    }
}
