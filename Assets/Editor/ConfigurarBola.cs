using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigurarBola
{
    [MenuItem("Herramientas/Bola/Colocar bola cerca del jugador")]
    public static void Preparar()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Sal de Play Mode antes de colocar la bola.");
        var escena = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var jugador = UnityEngine.Object.FindFirstObjectByType<Jugador>();
        if (jugador == null) throw new InvalidOperationException("No se encontro el jugador.");
        if (UnityEngine.Object.FindFirstObjectByType<Bola>() != null) return;

        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modelos/SteelBall.obj");
        if (modelo == null) throw new InvalidOperationException("No se encontro el modelo SteelBall.");
        var bola = new GameObject("Bola");
        Undo.RegisterCreatedObjectUndo(bola, "Colocar bola");
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(modelo, bola.transform);
        visual.name = "Modelo";
        var renderers = visual.GetComponentsInChildren<Renderer>();
        Bounds limites = renderers[0].bounds;
        foreach (var renderer in renderers) limites.Encapsulate(renderer.bounds);
        float escala = 0.8f / Mathf.Max(limites.size.x, limites.size.y, limites.size.z);
        visual.transform.localScale = Vector3.one * escala;
        visual.transform.localPosition = -limites.center * escala;

        var collider = bola.AddComponent<SphereCollider>();
        collider.radius = 0.4f;
        const string rutaMaterial = "Assets/Modelos/Materiales/Bola.asset";
        var material = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(rutaMaterial);
        if (material == null)
        {
            material = new PhysicMaterial("Bola")
            {
                dynamicFriction = 0.45f, staticFriction = 0.5f, bounciness = 0.25f,
                frictionCombine = PhysicMaterialCombine.Average,
                bounceCombine = PhysicMaterialCombine.Maximum
            };
            AssetDatabase.CreateAsset(material, rutaMaterial);
        }
        collider.sharedMaterial = material;
        var cuerpo = bola.AddComponent<Rigidbody>();
        cuerpo.mass = 1f;
        cuerpo.drag = 0.25f;
        cuerpo.angularDrag = 0.2f;
        cuerpo.interpolation = RigidbodyInterpolation.Interpolate;
        cuerpo.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        bola.AddComponent<Bola>();

        Vector3 frente = Vector3.ProjectOnPlane(jugador.transform.forward, Vector3.up).normalized;
        Vector3 posicion = jugador.transform.position + frente * 1.65f;
        // Apoyarla sobre el suelo real, sin empezar solapando el terreno.
        if (!Physics.Raycast(posicion + Vector3.up * 5f, Vector3.down,
            out RaycastHit suelo, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            throw new InvalidOperationException("No se encontro suelo para colocar la bola.");
        bola.transform.position = suelo.point + Vector3.up * 0.43f;
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/BolaConfiguracion.txt", "OK: bola fisica colocada en " + bola.transform.position + "\n");
        Debug.Log("BOLA_CONFIGURADA_OK");
    }
}
