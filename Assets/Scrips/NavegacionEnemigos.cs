using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-500)]
public class NavegacionEnemigos : MonoBehaviour
{
    public NavMeshData datos;
    private NavMeshDataInstance instancia;
    private void OnEnable()
    {
        if (datos != null) instancia = NavMesh.AddNavMeshData(datos);
    }
    private void OnDisable()
    {
        if (instancia.valid) instancia.Remove();
    }
}
