using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;

public static class ConfigurarEnemigos
{
    private const string Carpeta = "Assets/Modelos/Enemigo/";
    private const string Salida = "Assets/Enemigos/";
    private const string Escena = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Herramientas/Enemigos/Preparar enemigos y recalcular rutas")]
    public static void Preparar()
    {
        Directory.CreateDirectory(Salida);
        Directory.CreateDirectory(Salida + "Texturas");
        Directory.CreateDirectory("Logs/RespaldoEnemigos");
        if (!File.Exists("Logs/RespaldoEnemigos/SampleScene.antes.unity"))
            File.Copy(Escena, "Logs/RespaldoEnemigos/SampleScene.antes.unity");
        AssetDatabase.Refresh();
        foreach (string archivo in Directory.GetFiles(Carpeta, "*.fbx"))
        {
            string path = archivo.Replace('\\', '/');
            var importador = (ModelImporter)AssetImporter.GetAtPath(path);
            importador.animationType = ModelImporterAnimationType.Human;
            importador.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importador.importAnimation = true;
            importador.importCameras = false;
            importador.importLights = false;
            importador.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importador.SaveAndReimport();
            var clips = importador.defaultClipAnimations;
            foreach (var clip in clips)
            {
                bool repetir = path.Contains("Walking") || path.Contains("Fast Run");
                clip.loopTime = repetir;
                clip.loopPose = repetir;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = false;
                clip.keepOriginalPositionXZ = false;
                clip.heightFromFeet = true;
            }
            importador.clipAnimations = clips;
            importador.SaveAndReimport();
        }
        var modeloImportador = (ModelImporter)AssetImporter.GetAtPath(Carpeta + "Castle Guard 02.fbx");
        modeloImportador.ExtractTextures(Salida + "Texturas");
        AssetDatabase.Refresh();
        foreach (string textura in Directory.GetFiles(Salida + "Texturas", "*normal*.*").Where(p => !p.EndsWith(".meta")))
        {
            var importadorTextura = AssetImporter.GetAtPath(textura.Replace('\\', '/')) as TextureImporter;
            if (importadorTextura != null) { importadorTextura.textureType = TextureImporterType.NormalMap; importadorTextura.SaveAndReimport(); }
        }
        modeloImportador.SaveAndReimport();

        string rutaControl = Salida + "Guardia.controller";
        var controlador = AssetDatabase.LoadAssetAtPath<AnimatorController>(rutaControl);
        if (controlador == null) controlador = AnimatorController.CreateAnimatorControllerAtPath(rutaControl);
        var maquina = controlador.layers[0].stateMachine;
        foreach (var estado in maquina.states) maquina.RemoveState(estado.state);
        AgregarEstado(maquina, "Reposo", CargarClip("Assets/Animaciones/Paladin/Fuentes/Idle.fbx"), new Vector3(0, 0));
        AgregarEstado(maquina, "Caminar", CargarClip(Carpeta + "Castle Guard 02@Walking.fbx"), new Vector3(250, 0));
        AgregarEstado(maquina, "Correr", CargarClip(Carpeta + "Castle Guard 02@Fast Run.fbx"), new Vector3(500, 0));
        AnimationClip ataque = CargarClip(Carpeta + "Castle Guard 02@Standing Melee Attack Backhand.fbx");
        AgregarEstado(maquina, "Atacar", ataque, new Vector3(250, 150));
        AgregarEstado(maquina, "Morir", CargarClip(Carpeta + "Castle Guard 02@Sword And Shield Death.fbx"), new Vector3(500, 150));

        var raiz = new GameObject("Guardia enemigo");
        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Carpeta + "Castle Guard 02.fbx"));
        modelo.transform.SetParent(raiz.transform, false);
        var animador = modelo.GetComponent<Animator>();
        if (animador == null || animador.avatar == null || !animador.avatar.isValid || !animador.avatar.isHuman)
            throw new Exception("El guardia no tiene un avatar humanoide valido.");
        animador.runtimeAnimatorController = controlador;
        animador.applyRootMotion = false;
        animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var renders = modelo.GetComponentsInChildren<Renderer>();
        Bounds dimensiones = renders[0].bounds;
        foreach (var render in renders) dimensiones.Encapsulate(render.bounds);
        modelo.transform.localScale *= 1.8f / dimensiones.size.y;
        float escala = modelo.transform.localScale.x;
        modelo.transform.localPosition = Vector3.up * (-dimensiones.min.y * escala);
        // Materiales externos para que el prefab mantenga las texturas del FBX.
        var materiales = new Dictionary<Material, Material>();
        foreach (var render in renders)
        {
            Material[] lista = render.sharedMaterials;
            for (int i = 0; i < lista.Length; i++)
            {
                var original = lista[i];
                if (original == null) continue;
                if (!materiales.TryGetValue(original, out Material material))
                {
                    string ruta = Salida + original.name.Replace('/', '_') + ".mat";
                    material = AssetDatabase.LoadAssetAtPath<Material>(ruta);
                    if (material == null)
                    {
                        material = new Material(original);
                        material.shader = Shader.Find("Standard");
                        AssetDatabase.CreateAsset(material, ruta);
                    }
                    materiales.Add(original, material);
                    Debug.Log("Material guardia: " + material.name + ", textura: " + material.mainTexture);
                }
                lista[i] = material;
            }
            render.sharedMaterials = lista;
        }
        var capsula = raiz.AddComponent<CapsuleCollider>();
        capsula.center = Vector3.up * 0.9f;
        capsula.height = 1.8f;
        capsula.radius = 0.3f;
        var agente = raiz.AddComponent<NavMeshAgent>();
        agente.radius = 0.32f;
        agente.height = 1.8f;
        agente.speed = 1.5f;
        agente.acceleration = 14f;
        agente.angularSpeed = 480f;
        agente.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        var enemigo = raiz.AddComponent<Enemigo>();
        enemigo.animador = animador;
        enemigo.duracionAtaque = ataque.length;
        enemigo.instanteGolpe = ataque.length * 0.38f;
        enemigo.intervaloAtaque = Mathf.Max(1.5f, ataque.length + 0.25f);
        var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, Salida + "Guardia.prefab");
        UnityEngine.Object.DestroyImmediate(raiz);

        var escena = EditorSceneManager.OpenScene(Escena);
        var jugador = UnityEngine.Object.FindFirstObjectByType<Jugador>();
        if (jugador == null) throw new Exception("No se encontro el jugador.");
        var previo = GameObject.Find("Enemigos del bosque");
        if (previo != null) UnityEngine.Object.DestroyImmediate(previo);
        var grupo = new GameObject("Enemigos del bosque");
        var navegacion = grupo.AddComponent<NavegacionEnemigos>();
        var interfaz = grupo.AddComponent<InterfazCombate>();
        interfaz.jugador = jugador;
        NavMesh.RemoveAllNavMeshData();
        var fuentes = new List<NavMeshBuildSource>();
        var exclusiones = new List<NavMeshBuildMarkup>
        {
            new NavMeshBuildMarkup { root = jugador.transform, ignoreFromBuild = true },
            new NavMeshBuildMarkup { root = grupo.transform, ignoreFromBuild = true }
        };
        var limites = new Bounds(jugador.transform.position, new Vector3(240f, 140f, 240f));
        NavMeshBuilder.CollectSources(limites, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, exclusiones, fuentes);
        var ajustes = NavMesh.GetSettingsByIndex(0);
        ajustes.agentRadius = 0.36f;
        ajustes.agentHeight = 1.8f;
        ajustes.agentClimb = 0.4f;
        ajustes.agentSlope = 45f;
        ajustes.overrideVoxelSize = true;
        ajustes.voxelSize = 0.12f;
        var datos = NavMeshBuilder.BuildNavMeshData(ajustes, fuentes, limites, Vector3.zero, Quaternion.identity);
        if (datos == null) throw new Exception("No se pudo construir la navegacion.");
        string rutaDatos = Salida + "BosqueNavMesh.asset";
        if (AssetDatabase.LoadAssetAtPath<NavMeshData>(rutaDatos) != null) AssetDatabase.DeleteAsset(rutaDatos);
        AssetDatabase.CreateAsset(datos, rutaDatos);
        navegacion.datos = datos;
        var instancia = NavMesh.AddNavMeshData(datos);
        var colocados = BuscarPosicionesBajas(jugador);
        for (int i = 0; i < 8; i++)
        {
                var guardia = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                guardia.name = "Guardia " + (i + 1).ToString("00");
                guardia.transform.SetParent(grupo.transform);
                guardia.transform.SetPositionAndRotation(colocados[i], Quaternion.Euler(0, i * 137f, 0));
                guardia.GetComponent<Enemigo>().jugador = jugador;
                PrefabUtility.RecordPrefabInstancePropertyModifications(guardia.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(guardia.GetComponent<Enemigo>());
        }
        instancia.Remove();
        EditorUtility.SetDirty(controlador);
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/EnemigosConfiguracion.txt", "OK: 8 guardias, avatar humanoide, cinco estados de animacion, navegacion y combate.\nFuentes de navegacion: " + fuentes.Count + "\n" + string.Join("\n", colocados));
        Debug.Log("ENEMIGOS_CONFIGURADOS_OK");
    }

    private static List<Vector3> BuscarPosicionesBajas(Jugador jugador)
    {
        Terrain terreno = UnityEngine.Object.FindFirstObjectByType<Terrain>();
        if (terreno == null) throw new Exception("No se encontro el terreno del bosque.");
        Vector3 inicio = jugador.transform.position;
        var candidatos = new List<Vector3>();
        for (float z = 30f; z <= 105f; z += 5f)
        for (float x = -85f; x <= 85f; x += 5f)
        {
            Vector3 punto = inicio + new Vector3(x, 0f, z);
            punto.y = terreno.SampleHeight(punto) + terreno.transform.position.y;
            if (!NavMesh.SamplePosition(punto, out NavMeshHit muestra, 2f, NavMesh.AllAreas)) continue;
            if (muestra.position.y > inicio.y - 2f || Mathf.Abs(muestra.position.y - punto.y) > 1f) continue;
            if (Vector3.ProjectOnPlane(muestra.position - inicio, Vector3.up).magnitude < 35f) continue;
            candidatos.Add(muestra.position);
        }
        var elegidos = new List<Vector3>();
        var ruta = new NavMeshPath();
        Vector2[] zonas = { new Vector2(-30, 40), new Vector2(30, 40), new Vector2(-65, 65),
            new Vector2(65, 65), new Vector2(0, 70), new Vector2(-40, 100), new Vector2(40, 100), new Vector2(0, 105) };
        foreach (Vector2 zona in zonas)
        {
            Vector3 objetivo = inicio + new Vector3(zona.x, 0, zona.y);
            bool encontrado = false;
            foreach (Vector3 candidato in candidatos.OrderBy(p => Vector3.ProjectOnPlane(p - objetivo, Vector3.up).sqrMagnitude))
            {
                if (elegidos.Any(p => Vector3.Distance(p, candidato) < 22f)) continue;
                if (elegidos.Count > 0 && (!NavMesh.CalculatePath(elegidos[0], candidato, NavMesh.AllAreas, ruta) ||
                    ruta.status != NavMeshPathStatus.PathComplete)) continue;
                elegidos.Add(candidato);
                encontrado = true;
                break;
            }
            if (!encontrado) throw new Exception("No hay suficiente espacio transitable en la zona baja para dispersar los ocho enemigos. Candidatos: " + candidatos.Count);
        }
        return elegidos;
    }

    [MenuItem("Herramientas/Enemigos/Dispersar enemigos en la zona baja")]
    public static void Reubicar()
    {
        if (EditorApplication.isPlaying) throw new Exception("Sal de Play Mode antes de reubicar los enemigos.");
        var jugador = UnityEngine.Object.FindFirstObjectByType<Jugador>();
        var navegacion = UnityEngine.Object.FindFirstObjectByType<NavegacionEnemigos>();
        var enemigos = UnityEngine.Object.FindObjectsByType<Enemigo>(FindObjectsSortMode.None).OrderBy(e => e.name).ToArray();
        if (jugador == null || navegacion == null || enemigos.Length != 8) throw new Exception("Se necesitan el jugador, la navegacion y los ocho guardias.");
        var instancia = NavMesh.AddNavMeshData(navegacion.datos);
        try
        {
            var posiciones = BuscarPosicionesBajas(jugador);
            Undo.RecordObjects(enemigos.Select(e => (UnityEngine.Object)e.transform).ToArray(), "Dispersar enemigos abajo");
            for (int i = 0; i < enemigos.Length; i++)
            {
                enemigos[i].transform.SetPositionAndRotation(posiciones[i], Quaternion.Euler(0, i * 137f, 0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(enemigos[i].transform);
            }
            EditorSceneManager.MarkSceneDirty(jugador.gameObject.scene);
            EditorSceneManager.SaveScene(jugador.gameObject.scene);
            File.WriteAllText("Logs/EnemigosDistribucion.txt", "OK: ocho enemigos en la zona baja, a 35 m o mas del inicio y separados al menos 22 m.\n" +
                string.Join("\n", posiciones.Select(p => p.ToString("F2"))));
        }
        finally { instancia.Remove(); }
    }

    private static AnimationClip CargarClip(string ruta)
    {
        return AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
    }

    [MenuItem("Herramientas/Enemigos/Actualizar animacion de ataque")]
    public static void ActualizarAtaque()
    {
        if (EditorApplication.isPlaying) throw new Exception("Sal de Play Mode antes de actualizar el ataque.");
        string path = Carpeta + "Castle Guard 02@Standing Melee Attack Backhand.fbx";
        AssetDatabase.ImportAsset(path);
        var importador = (ModelImporter)AssetImporter.GetAtPath(path);
        importador.animationType = ModelImporterAnimationType.Human;
        importador.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importador.importAnimation = true;
        importador.importCameras = false;
        importador.importLights = false;
        importador.materialImportMode = ModelImporterMaterialImportMode.None;
        importador.SaveAndReimport();
        var clips = importador.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.loopTime = false;
            clip.loopPose = false;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = false;
            clip.keepOriginalPositionXZ = false;
            clip.heightFromFeet = true;
        }
        importador.clipAnimations = clips;
        importador.SaveAndReimport();
        AnimationClip ataque = CargarClip(path);
        if (!ataque.isHumanMotion || ataque.isLooping) throw new Exception("El ataque debe ser humanoide y sin bucle.");
        var controlador = AssetDatabase.LoadAssetAtPath<AnimatorController>(Salida + "Guardia.controller");
        var estado = controlador.layers[0].stateMachine.states.First(s => s.state.name == "Atacar").state;
        estado.motion = ataque;
        EditorUtility.SetDirty(estado);
        EditorUtility.SetDirty(controlador);
        var prefab = PrefabUtility.LoadPrefabContents(Salida + "Guardia.prefab");
        try
        {
            var enemigo = prefab.GetComponent<Enemigo>();
            enemigo.duracionAtaque = ataque.length;
            enemigo.instanteGolpe = ataque.length * 0.42f;
            enemigo.intervaloAtaque = Mathf.Max(1.5f, ataque.length + 0.25f);
            PrefabUtility.SaveAsPrefabAsset(prefab, Salida + "Guardia.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
        AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/EnemigosAtaque.txt", "OK: " + path + "\nDuracion: " + ataque.length +
            "\nImpacto: " + ataque.length * 0.42f + "\nPosiciones originales conservadas.");
    }

    private static void AgregarEstado(AnimatorStateMachine maquina, string nombre, AnimationClip clip, Vector3 posicion)
    {
        if (clip == null) throw new Exception("Falta la animacion " + nombre);
        var estado = maquina.AddState(nombre, posicion);
        estado.motion = clip;
        if (nombre == "Reposo") maquina.defaultState = estado;
    }
}
