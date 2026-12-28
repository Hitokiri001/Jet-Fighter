using System;
using System.Collections.Generic;
using System.IO;
using Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class ManhattanBattleSceneAutoBuild
{
    const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    const string BattleScenePath = "Assets/Scenes/ManhattanBattleScene.unity";
    const string BuildPreference = "JetFighter.ManhattanBattleScene.BuildAttempted.v1";

    static ManhattanBattleSceneAutoBuild()
    {
        EditorApplication.update += TryBuildAfterImport;
    }

    static void TryBuildAfterImport()
    {
        if (EditorPrefs.GetBool(BuildPreference, false))
        {
            EditorApplication.update -= TryBuildAfterImport;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != SampleScenePath || activeScene.isDirty)
            return;

        if (File.Exists(BattleScenePath))
        {
            EditorPrefs.SetBool(BuildPreference, true);
            EditorApplication.update -= TryBuildAfterImport;
            return;
        }

        EditorPrefs.SetBool(BuildPreference, true);
        try
        {
            ManhattanBattleSceneBuilder.BuildBattleScene(1024f, BattleScenePath);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Debug.LogError("Manhattan battle scene auto-build stopped. Use Jet Fighter > Manhattan > Build Battle Scene to retry after fixing the reported issue.");
        }
        finally
        {
            EditorApplication.update -= TryBuildAfterImport;
        }
    }
}

[InitializeOnLoad]
static class ManhattanBattleSceneStreamingUpgrade
{
    const string UpgradePreference = "JetFighter.ManhattanStreamingCollisionUpgrade.v1";
    const string BattleScenePath = "Assets/Scenes/ManhattanBattleScene.unity";

    static ManhattanBattleSceneStreamingUpgrade()
    {
        EditorApplication.update += TryUpgradeAfterImport;
    }

    static void TryUpgradeAfterImport()
    {
        if (EditorPrefs.GetBool(UpgradePreference, false))
        {
            EditorApplication.update -= TryUpgradeAfterImport;
            return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene loadedScene = SceneManager.GetSceneByPath(BattleScenePath);
        if (loadedScene.IsValid() && loadedScene.isLoaded && loadedScene.isDirty)
            return;

        EditorApplication.update -= TryUpgradeAfterImport;
        try
        {
            ManhattanBattleSceneBuilder.UpgradeExistingBattleSceneToStreaming();
            EditorPrefs.SetBool(UpgradePreference, true);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Debug.LogError("Manhattan streaming upgrade did not finish. Use Jet Fighter > Manhattan > Install Streaming and City Collision to retry.");
        }
    }
}

public static class ManhattanBattleSceneBuilder
{
    const float EnvironmentScale = 3f;
    const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    const string BattleScenePath = "Assets/Scenes/ManhattanBattleScene.unity";
    const string OutputFolder = "Assets/Manhattan/Generated/Environment";

    [MenuItem("Jet Fighter/Manhattan/Install Streaming and City Collision")]
    public static void UpgradeExistingBattleSceneToStreaming()
    {
        string cityPrefabPath = ManhattanCityChunkBuilder.BuildChunks(1024f, false);
        if (string.IsNullOrEmpty(cityPrefabPath))
            throw new InvalidOperationException("The Manhattan chunk builder did not return a prefab path.");

        string runFolder = Path.GetDirectoryName(cityPrefabPath).Replace('\\', '/');
        ManhattanChunkCatalog catalog = AssetDatabase.LoadAssetAtPath<ManhattanChunkCatalog>(runFolder + "/Manhattan_Chunk_Catalog.asset");
        if (catalog == null)
            throw new InvalidOperationException("The Manhattan chunk catalog could not be loaded.");

        Scene scene = SceneManager.GetSceneByPath(BattleScenePath);
        bool openedForUpgrade = !scene.IsValid() || !scene.isLoaded;
        if (openedForUpgrade)
            scene = EditorSceneManager.OpenScene(BattleScenePath, OpenSceneMode.Additive);

        try
        {
            GameObject environment = FindSceneRoot(scene, "Manhattan Battlefield Environment");
            if (environment == null)
                throw new InvalidOperationException("Manhattan Battlefield Environment was not found in the battle scene.");

            AircraftFlightController aircraft = FindSceneComponent<AircraftFlightController>(scene);
            if (aircraft == null)
                throw new InvalidOperationException("AircraftFlightController was not found in the battle scene.");

            Transform oldCity = environment.transform.Find("Manhattan City - Spatial Chunks");
            if (oldCity != null)
                UnityEngine.Object.DestroyImmediate(oldCity.gameObject);

            Transform streamedCity = environment.transform.Find("Manhattan City - Streamed Chunks");
            GameObject streamedRoot;
            if (streamedCity == null)
            {
                streamedRoot = new GameObject("Manhattan City - Streamed Chunks");
                streamedRoot.transform.SetParent(environment.transform, false);
            }
            else
                streamedRoot = streamedCity.gameObject;

            streamedRoot.transform.localPosition = Vector3.zero;
            streamedRoot.transform.localRotation = Quaternion.identity;
            streamedRoot.transform.localScale = Vector3.one;
            ManhattanChunkStreamer streamer = streamedRoot.GetComponent<ManhattanChunkStreamer>();
            if (streamer == null) streamer = streamedRoot.AddComponent<ManhattanChunkStreamer>();
            streamer.Configure(catalog, aircraft.transform);
            EditorUtility.SetDirty(streamer);

            Transform mountain = environment.transform.Find("Perlin Mountain Ring");
            if (mountain != null)
            {
                MeshFilter filter = mountain.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                {
                    MeshCollider collider = mountain.GetComponent<MeshCollider>();
                    if (collider == null) collider = mountain.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = null;
                    collider.sharedMesh = filter.sharedMesh;
                    collider.convex = false;
                    EditorUtility.SetDirty(collider);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unity could not save the Manhattan streaming scene.");
            Debug.Log($"Installed Manhattan chunk streaming and static collision in {BattleScenePath}. " +
                      $"{catalog.coordinates.Length} cells; load radius 1; unload radius 2.");
        }
        finally
        {
            if (openedForUpgrade)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    static GameObject FindSceneRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    static T FindSceneComponent<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null) return component;
        }
        return null;
    }

    [MenuItem("Jet Fighter/Manhattan/Build Battle Scene")]
    public static void BuildBattleSceneFromMenu()
    {
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/ManhattanBattleScene.unity");
        BuildBattleScene(1024f, path);
    }

    public static void BuildBattleSceneFromBatch()
    {
        const string path = "Assets/Scenes/ManhattanBattleScene.unity";
        if (File.Exists(path))
            throw new InvalidOperationException("ManhattanBattleScene already exists. Use the Unity menu to create a separate revision.");
        BuildBattleScene(1024f, path);
    }

    public static void BuildBattleScene(float chunkSize, string scenePath)
    {
        Scene sourceScene = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
        string cityPrefabPath = ManhattanCityChunkBuilder.BuildChunks(chunkSize, false);
        if (string.IsNullOrEmpty(cityPrefabPath))
            throw new InvalidOperationException("The Manhattan chunk builder did not return a prefab path.");

        string runFolder = Path.GetDirectoryName(cityPrefabPath).Replace('\\', '/');
        ManhattanChunkCatalog catalog = AssetDatabase.LoadAssetAtPath<ManhattanChunkCatalog>(runFolder + "/Manhattan_Chunk_Catalog.asset");
        if (catalog == null)
            throw new InvalidOperationException("The Manhattan chunk catalog could not be loaded.");

        GameObject cityPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cityPrefabPath);
        if (cityPrefab == null)
            throw new InvalidOperationException("Could not load generated city prefab: " + cityPrefabPath);

        GameObject cityPreview = PrefabUtility.InstantiatePrefab(cityPrefab, sourceScene) as GameObject;
        if (cityPreview == null)
            throw new InvalidOperationException("Could not create a temporary city bounds preview.");
        cityPreview.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Bounds cityBounds = CalculateWorldBounds(cityPreview);
        UnityEngine.Object.DestroyImmediate(cityPreview);

        string environmentFolder = CreateEnvironmentFolder();
        GameObject environmentRoot = new GameObject("Manhattan Battlefield Environment");
        SceneManager.MoveGameObjectToScene(environmentRoot, sourceScene);

        GameObject city = new GameObject("Manhattan City - Streamed Chunks");
        SceneManager.MoveGameObjectToScene(city, sourceScene);
        city.transform.SetParent(environmentRoot.transform, false);
        ManhattanChunkStreamer chunkStreamer = city.AddComponent<ManhattanChunkStreamer>();

        GameObject placeholderGround = GameObject.Find("Plane");
        if (placeholderGround != null)
            placeholderGround.SetActive(false);

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");
        if (litShader == null)
            throw new InvalidOperationException("Could not find a lit shader for the Manhattan environment materials.");

        Material waterMaterial = CreateMaterial(environmentFolder, "Harbor Water", litShader,
            new Color(0.025f, 0.12f, 0.18f, 1f), 0.36f, 0.78f);
        Material mountainMaterial = CreateMaterial(environmentFolder, "Perlin Ridge Rock", litShader,
            new Color(0.17f, 0.21f, 0.22f, 1f), 0.08f, 0.24f);
        Material deckMaterial = CreateMaterial(environmentFolder, "Carrier Deck", litShader,
            new Color(0.10f, 0.13f, 0.16f, 1f), 0.12f, 0.28f);
        Material stripeMaterial = CreateMaterial(environmentFolder, "Runway Marking", litShader,
            new Color(0.64f, 0.84f, 0.86f, 1f), 0.05f, 0.3f);
        Material lightMaterial = CreateMaterial(environmentFolder, "Runway Edge Light", litShader,
            new Color(0.20f, 0.92f, 1f, 1f), 0f, 0.4f);
        SetEmission(lightMaterial, new Color(0.08f, 0.75f, 0.95f, 1f));

        CreateWater(environmentRoot.transform, waterMaterial, cityBounds);
        CreateMountainRing(environmentRoot.transform, mountainMaterial, environmentFolder, cityBounds);
        Vector3 spawnPosition = CreateLaunchDeck(environmentRoot.transform, deckMaterial, stripeMaterial, lightMaterial, cityBounds);
        AircraftFlightController aircraft = PlaceAircraft(spawnPosition);
        // Scale the environment as a whole so streamed chunks and colliders retain
        // their shared coordinate system. Keep the aircraft at its authored size.
        environmentRoot.transform.localScale = Vector3.one * EnvironmentScale;
        Vector3 scaledSpawn = environmentRoot.transform.TransformPoint(spawnPosition);
        scaledSpawn.y -= 0.25f * (EnvironmentScale - 1f); // retain clearance above the deck
        Vector3 spawnOffset = scaledSpawn - aircraft.transform.position;
        aircraft.transform.position = scaledSpawn;
        foreach (Camera camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))
            if (!camera.transform.IsChildOf(aircraft.transform))
                camera.transform.position += spawnOffset;
        chunkStreamer.Configure(catalog, aircraft.transform);
        EditorUtility.SetDirty(chunkStreamer);
        ConfigureDistantView();
        ConfigureAtmosphere();
        AssetDatabase.SaveAssets();

        if (!EditorSceneManager.SaveScene(sourceScene, scenePath))
            throw new InvalidOperationException("Unity failed to save the Manhattan battle scene to " + scenePath);

        RegisterAsFirstBuildScene(scenePath);
        SceneManager.SetActiveScene(sourceScene);
        Debug.Log($"Built Manhattan battle scene: {scenePath}; city bounds {cityBounds.size.x:0} x {cityBounds.size.z:0} m; " +
                  $"1,024 m cells; launch deck, harbor, and Perlin ridge ring added.");
    }

    static Bounds CalculateWorldBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            throw new InvalidOperationException("The generated city prefab has no renderers.");
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    static string CreateEnvironmentFolder()
    {
        Directory.CreateDirectory(OutputFolder);
        string baseName = "BattleScene_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = OutputFolder + "/" + baseName;
        int suffix = 1;
        while (Directory.Exists(path))
            path = OutputFolder + "/" + baseName + "_" + suffix++;
        Directory.CreateDirectory(path);
        AssetDatabase.Refresh();
        return path;
    }

    static Material CreateMaterial(string folder, string name, Shader shader, Color color, float metallic, float smoothness)
    {
        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name.Replace(' ', '_') + ".mat"));
        return material;
    }

    static void SetEmission(Material material, Color color)
    {
        if (!material.HasProperty("_EmissionColor")) return;
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color);
    }

    static void CreateWater(Transform parent, Material material, Bounds cityBounds)
    {
        GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        water.name = "Harbor Water - Sea Level";
        water.transform.SetParent(parent, false);
        water.transform.position = new Vector3(cityBounds.center.x, -45f, cityBounds.center.z);
        water.transform.localScale = new Vector3(2400f, 1f, 2200f);
        UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
        MeshRenderer renderer = water.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static void CreateMountainRing(Transform parent, Material material, string assetFolder, Bounds cityBounds)
    {
        const float margin = 2200f;
        const int segmentsX = 128;
        const int segmentsZ = 104;
        float centerX = cityBounds.center.x;
        float centerZ = cityBounds.center.z;
        float halfX = cityBounds.extents.x + 80f;
        float halfZ = cityBounds.extents.z + 80f;
        float outerX = halfX + margin;
        float outerZ = halfZ + margin;
        Vector3[] vertices = new Vector3[(segmentsX + 1) * (segmentsZ + 1)];
        Vector2[] uv = new Vector2[vertices.Length];

        for (int z = 0; z <= segmentsZ; z++)
        {
            float worldZ = centerZ + Mathf.Lerp(-outerZ, outerZ, z / (float)segmentsZ);
            for (int x = 0; x <= segmentsX; x++)
            {
                float worldX = centerX + Mathf.Lerp(-outerX, outerX, x / (float)segmentsX);
                float outsideDistance = Mathf.Max(Mathf.Abs(worldX - centerX) - halfX, Mathf.Abs(worldZ - centerZ) - halfZ);
                float t = Mathf.Clamp01(outsideDistance / margin);
                float envelope = Mathf.Sin(t * Mathf.PI);
                float broadNoise = Mathf.PerlinNoise((worldX + 16420f) * 0.00055f, (worldZ + 7380f) * 0.00055f);
                float ridgeNoise = Mathf.PerlinNoise((worldX - 3100f) * 0.00175f, (worldZ + 11900f) * 0.00175f);
                float fineNoise = Mathf.PerlinNoise((worldX + 5600f) * 0.0048f, (worldZ - 2140f) * 0.0048f);
                float peak = 130f + broadNoise * 560f + ridgeNoise * 290f + fineNoise * 80f;
                int index = z * (segmentsX + 1) + x;
                vertices[index] = new Vector3(worldX, envelope * peak, worldZ);
                uv[index] = new Vector2(worldX / 140f, worldZ / 140f);
            }
        }

        List<int> triangles = new List<int>(segmentsX * segmentsZ * 6);
        for (int z = 0; z < segmentsZ; z++)
        {
            float cellCenterZ = centerZ + Mathf.Lerp(-outerZ, outerZ, (z + 0.5f) / segmentsZ);
            for (int x = 0; x < segmentsX; x++)
            {
                float cellCenterX = centerX + Mathf.Lerp(-outerX, outerX, (x + 0.5f) / segmentsX);
                if (Mathf.Abs(cellCenterX - centerX) < halfX && Mathf.Abs(cellCenterZ - centerZ) < halfZ)
                    continue;

                int a = z * (segmentsX + 1) + x;
                int b = a + 1;
                int c = a + segmentsX + 1;
                int d = c + 1;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }

        Mesh mesh = new Mesh { name = "Manhattan_Perlin_Mountain_Ring", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(assetFolder + "/Manhattan_Perlin_Mountain_Ring.asset"));

        GameObject mountains = new GameObject("Perlin Mountain Ring");
        mountains.transform.SetParent(parent, false);
        mountains.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = mountains.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        MeshCollider collider = mountains.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = false;
    }

    static Vector3 CreateLaunchDeck(Transform parent, Material deckMaterial, Material stripeMaterial,
        Material lightMaterial, Bounds cityBounds)
    {
        const float deckWidth = 120f;
        const float deckLength = 720f;
        float cityMinZ = cityBounds.min.z;
        float deckCenterZ = cityMinZ - deckLength * 0.5f + 8f;

        GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        deck.name = "Hudson Launch Deck";
        deck.transform.SetParent(parent, false);
        deck.transform.position = new Vector3(cityBounds.center.x, 5f, deckCenterZ);
        deck.transform.localScale = new Vector3(deckWidth, 10f, deckLength);
        deck.GetComponent<MeshRenderer>().sharedMaterial = deckMaterial;

        float deckStart = deckCenterZ - deckLength * 0.5f;
        float deckEnd = deckCenterZ + deckLength * 0.5f;
        for (float z = deckStart + 35f; z < deckEnd - 25f; z += 55f)
            CreateDeckCube(parent, "Runway Center Dashes", stripeMaterial,
                new Vector3(cityBounds.center.x, 10.08f, z), new Vector3(3.2f, 0.16f, 23f));

        for (float z = deckStart + 24f; z <= deckEnd - 24f; z += 48f)
        {
            CreateDeckCube(parent, "Port Runway Light", lightMaterial,
                new Vector3(cityBounds.center.x - deckWidth * 0.5f + 5f, 10.18f, z), new Vector3(1.2f, 0.8f, 1.2f));
            CreateDeckCube(parent, "Starboard Runway Light", lightMaterial,
                new Vector3(cityBounds.center.x + deckWidth * 0.5f - 5f, 10.18f, z), new Vector3(1.2f, 0.8f, 1.2f));
        }

        return new Vector3(cityBounds.center.x, 10.25f, deckStart + 92f);
    }

    static void CreateDeckCube(Transform parent, string name, Material material, Vector3 position, Vector3 size)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.position = position;
        cube.transform.localScale = size;
        MeshRenderer renderer = cube.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
    }

    static AircraftFlightController PlaceAircraft(Vector3 spawnPosition)
    {
        AircraftFlightController aircraft = UnityEngine.Object.FindObjectOfType<AircraftFlightController>();
        if (aircraft == null)
            throw new InvalidOperationException("SampleScene does not contain an AircraftFlightController.");

        aircraft.transform.SetPositionAndRotation(spawnPosition, Quaternion.identity);
        Rigidbody body = aircraft.GetComponent<Rigidbody>();
        if (body != null)
        {
            if (body.isKinematic)
                body.isKinematic = false;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        SerializedObject serializedAircraft = new SerializedObject(aircraft);
        SerializedProperty engineRunning = serializedAircraft.FindProperty("engineRunning");
        SerializedProperty throttle = serializedAircraft.FindProperty("throttle");
        if (engineRunning != null) engineRunning.boolValue = false;
        if (throttle != null) throttle.floatValue = 0f;
        serializedAircraft.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(aircraft);

        AircraftMobileHud hud = UnityEngine.Object.FindObjectOfType<AircraftMobileHud>(true);
        if (hud != null)
        {
            hud.aircraft = aircraft;
            EditorUtility.SetDirty(hud);
        }

        return aircraft;
    }

    static void ConfigureDistantView()
    {
        foreach (Camera camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))
        {
            camera.farClipPlane = 14000f * EnvironmentScale;
            EditorUtility.SetDirty(camera);
        }

        CinemachineVirtualCamera virtualCamera = UnityEngine.Object.FindObjectOfType<CinemachineVirtualCamera>(true);
        if (virtualCamera != null)
        {
            LensSettings lens = virtualCamera.m_Lens;
            lens.FarClipPlane = 14000f * EnvironmentScale;
            virtualCamera.m_Lens = lens;
            EditorUtility.SetDirty(virtualCamera);
        }
    }

    static void ConfigureAtmosphere()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.48f, 0.58f, 0.64f, 1f);
        RenderSettings.fogStartDistance = 4200f * EnvironmentScale;
        RenderSettings.fogEndDistance = 13500f * EnvironmentScale;

        Light sun = UnityEngine.Object.FindObjectOfType<Light>();
        if (sun != null && sun.type == LightType.Directional)
        {
            sun.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            sun.intensity = 1.6f;
            EditorUtility.SetDirty(sun);
        }
    }

    static void RegisterAsFirstBuildScene(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(scenePath, true)
        };
        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (existing.path == scenePath)
                continue;
            scenes.Add(existing);
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
