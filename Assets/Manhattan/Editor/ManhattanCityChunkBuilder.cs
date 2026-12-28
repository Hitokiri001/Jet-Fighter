using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Splits the Manhattan FBX into spatially cullable cells while preserving its imported materials.
/// The source FBX remains untouched; each run writes a new prefab and mesh assets.
/// </summary>
public static class ManhattanCityChunkBuilder
{
    const string SourcePath = "Assets/Manhattan/Source/Manhattan.fbx";
    const string OutputRoot = "Assets/Manhattan/Generated";
    const string ResourcesChunkFolder = "Assets/Resources/Manhattan/Chunks";

    [MenuItem("Jet Fighter/Manhattan/Build Spatial Chunks (256 m)")]
    static void Build256mChunks() => BuildChunks(256f, true);

    [MenuItem("Jet Fighter/Manhattan/Build Spatial Chunks (256 m)", true)]
    static bool ValidateBuild256mChunks() => AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath) != null;

    [MenuItem("Jet Fighter/Manhattan/Build Spatial Chunks (1024 m)")]
    static void Build1024mChunks() => BuildChunks(1024f, true);

    [MenuItem("Jet Fighter/Manhattan/Build Spatial Chunks (1024 m)", true)]
    static bool ValidateBuild1024mChunks() => AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath) != null;

    public static string BuildChunks(float chunkSize, bool showDialog)
    {
        ModelImporter importer = AssetImporter.GetAtPath(SourcePath) as ModelImporter;
        if (importer == null)
        {
            if (showDialog) EditorUtility.DisplayDialog("Manhattan import", "The FBX has not finished importing yet. Wait for Unity to finish, then try again.", "OK");
            return null;
        }

        if (!importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
        if (source == null)
        {
            if (showDialog) EditorUtility.DisplayDialog("Manhattan import", "Unity could not load the Manhattan FBX.", "OK");
            return null;
        }

        string runFolder = CreateRunFolder();
        string meshFolder = runFolder + "/Meshes";
        Directory.CreateDirectory(meshFolder);
        AssetDatabase.Refresh();

        GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
        if (instance == null)
            throw new InvalidOperationException("Could not create a temporary instance of the Manhattan FBX.");

        instance.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            MeshFilter[] filters = instance.GetComponentsInChildren<MeshFilter>(true);
            Bounds bounds;
            if (!TryCalculateBounds(filters, out bounds))
            {
                if (showDialog) EditorUtility.DisplayDialog("Manhattan import", "The FBX contains no readable MeshFilter and MeshRenderer pairs.", "OK");
                return null;
            }

            float minX = bounds.min.x;
            float minZ = bounds.min.z;
            Vector3 horizontalCenter = new Vector3(bounds.center.x, 0f, bounds.center.z);
            Dictionary<ChunkCoord, ChunkData> chunks = new Dictionary<ChunkCoord, ChunkData>();
            int sourceMeshCount = 0;
            long sourceTriangleCount = 0;

            int filterIndex = 0;
            foreach (MeshFilter filter in filters)
            {
                EditorUtility.DisplayProgressBar("Building Manhattan chunks", "Reading city meshes and assigning triangles to spatial cells...",
                    0.72f * filterIndex / Mathf.Max(1, filters.Length));
                filterIndex++;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                Mesh mesh = filter.sharedMesh;
                if (renderer == null || !renderer.enabled || mesh == null)
                    continue;

                SourceMeshData sourceData;
                try
                {
                    sourceData = new SourceMeshData(filter.transform, mesh);
                }
                catch (UnityException)
                {
                    Debug.LogError($"Manhattan mesh '{mesh.name}' is not readable. Enable Read/Write on its FBX importer and retry.");
                    return null;
                }

                sourceMeshCount++;
                Material[] materials = renderer.sharedMaterials;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    if (mesh.GetTopology(submesh) != MeshTopology.Triangles)
                        continue;

                    int[] indices = mesh.GetTriangles(submesh);
                    Material material = submesh < materials.Length ? materials[submesh] : null;
                    for (int triangle = 0; triangle + 2 < indices.Length; triangle += 3)
                    {
                        int ia = indices[triangle];
                        int ib = indices[triangle + 1];
                        int ic = indices[triangle + 2];
                        Vector3 a = sourceData.worldVertices[ia];
                        Vector3 b = sourceData.worldVertices[ib];
                        Vector3 c = sourceData.worldVertices[ic];
                        Vector3 centroid = (a + b + c) / 3f;
                        ChunkCoord coord = new ChunkCoord(
                            Mathf.FloorToInt((centroid.x - minX) / chunkSize),
                            Mathf.FloorToInt((centroid.z - minZ) / chunkSize));

                        ChunkData chunk;
                        if (!chunks.TryGetValue(coord, out chunk))
                            chunks.Add(coord, chunk = new ChunkData(coord));

                        MaterialMeshData materialMesh = chunk.GetMaterialMesh(material);
                        Vector3 cellOrigin = new Vector3(minX + coord.x * chunkSize, bounds.min.y,
                            minZ + coord.z * chunkSize);
                        materialMesh.AddTriangle(sourceData, ia, ib, ic, cellOrigin);
                        chunk.collisionMesh.AddTriangle(sourceData, ia, ib, ic, cellOrigin);
                        sourceTriangleCount++;
                    }
                }
            }

            if (chunks.Count == 0)
            {
                if (showDialog) EditorUtility.DisplayDialog("Manhattan import", "No triangle geometry was found in the FBX.", "OK");
                return null;
            }

            GameObject chunkRoot = new GameObject("Manhattan_Chunked");
            chunkRoot.transform.position = Vector3.zero;
            int chunkIndex = 0;
            int materialMeshCount = 0;
            long collisionVertexCount = 0;
            Directory.CreateDirectory(ResourcesChunkFolder);
            AssetDatabase.Refresh();
            List<ChunkData> orderedChunks = new List<ChunkData>(chunks.Values);
            orderedChunks.Sort((a, b) => a.coord.CompareTo(b.coord));

            foreach (ChunkData chunk in orderedChunks)
            {
                EditorUtility.DisplayProgressBar("Building Manhattan chunks", $"Writing {chunk.coord.x},{chunk.coord.z}...",
                    0.72f + 0.23f * chunkIndex / Mathf.Max(1, orderedChunks.Count));
                string chunkName = $"Chunk_X{chunk.coord.x:D2}_Z{chunk.coord.z:D2}";
                Vector3 cellOrigin = new Vector3(minX + chunk.coord.x * chunkSize, bounds.min.y,
                    minZ + chunk.coord.z * chunkSize);
                GameObject chunkObject = new GameObject(chunkName);
                chunkObject.transform.SetParent(chunkRoot.transform, false);
                chunkObject.transform.localPosition = new Vector3(
                    cellOrigin.x - horizontalCenter.x,
                    0f,
                    cellOrigin.z - horizontalCenter.z);

                chunk.materialMeshes.Sort((a, b) => string.Compare(
                    a.material != null ? a.material.name : "",
                    b.material != null ? b.material.name : "",
                    StringComparison.Ordinal));

                int materialIndex = 0;
                foreach (MaterialMeshData materialMesh in chunk.materialMeshes)
                {
                    if (materialMesh.triangles.Count == 0)
                        continue;

                    Mesh outputMesh = materialMesh.CreateMesh(chunkName);
                    string materialName = Sanitize(materialMesh.material != null ? materialMesh.material.name : "NoMaterial");
                    string meshPath = $"{meshFolder}/{chunkName}_M{materialIndex:D2}_{materialName}.asset";
                    AssetDatabase.CreateAsset(outputMesh, AssetDatabase.GenerateUniqueAssetPath(meshPath));

                    GameObject materialObject = new GameObject($"Surface_{materialIndex:D2}_{materialName}");
                    materialObject.transform.SetParent(chunkObject.transform, false);
                    materialObject.AddComponent<MeshFilter>().sharedMesh = outputMesh;
                    MeshRenderer outputRenderer = materialObject.AddComponent<MeshRenderer>();
                    if (materialMesh.material != null)
                        outputRenderer.sharedMaterial = materialMesh.material;
                    outputRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    outputRenderer.receiveShadows = true;
                    materialMeshCount++;
                    materialIndex++;
                }

                Mesh collisionMesh = chunk.collisionMesh.CreateMesh(chunkName);
                collisionVertexCount += collisionMesh.vertexCount;
                string collisionPath = $"{meshFolder}/{chunkName}_Collision.asset";
                AssetDatabase.CreateAsset(collisionMesh, AssetDatabase.GenerateUniqueAssetPath(collisionPath));
                MeshCollider meshCollider = chunkObject.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = collisionMesh;
                meshCollider.convex = false;
                meshCollider.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation
                    | MeshColliderCookingOptions.EnableMeshCleaning
                    | MeshColliderCookingOptions.WeldColocatedVertices;

                string streamedPrefabPath = $"{ResourcesChunkFolder}/{chunkName}.prefab";
                GameObject streamedChunk = UnityEngine.Object.Instantiate(chunkObject);
                streamedChunk.name = chunkName;
                streamedChunk.transform.SetParent(null, true);
                GameObject savedStreamedChunk = PrefabUtility.SaveAsPrefabAsset(streamedChunk, streamedPrefabPath);
                UnityEngine.Object.DestroyImmediate(streamedChunk);
                if (savedStreamedChunk == null)
                    throw new InvalidOperationException("Unity could not save streamed city chunk: " + streamedPrefabPath);

                chunkIndex++;
            }

            ManhattanChunkCatalog catalog = ScriptableObject.CreateInstance<ManhattanChunkCatalog>();
            catalog.cellSize = chunkSize;
            catalog.gridOrigin = new Vector2(minX - horizontalCenter.x, minZ - horizontalCenter.z);
            catalog.centeredCitySize = new Vector3(bounds.size.x, bounds.size.y, bounds.size.z);
            catalog.coordinates = new Vector2Int[orderedChunks.Count];
            for (int i = 0; i < orderedChunks.Count; i++)
                catalog.coordinates[i] = new Vector2Int(orderedChunks[i].coord.x, orderedChunks[i].coord.z);
            string catalogPath = runFolder + "/Manhattan_Chunk_Catalog.asset";
            AssetDatabase.CreateAsset(catalog, catalogPath);

            string prefabPath = runFolder + "/Manhattan_Chunked.prefab";
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(chunkRoot, prefabPath);
            UnityEngine.Object.DestroyImmediate(chunkRoot);
            if (savedPrefab == null)
                throw new InvalidOperationException("Unity could not save the generated Manhattan prefab.");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"Built Manhattan chunks: {chunkIndex} spatial cells, {materialMeshCount} material meshes, " +
                      $"{sourceMeshCount} source meshes, {sourceTriangleCount:N0} triangles, " +
                      $"{collisionVertexCount:N0} collision vertices, {chunkSize:0} m cells. " +
                      $"Prefab: {prefabPath}");
            if (showDialog)
                EditorUtility.DisplayDialog("Manhattan chunks ready",
                    $"Built {chunkIndex} spatial chunks from {sourceTriangleCount:N0} triangles.\n\nPrefab saved at:\n{prefabPath}", "OK");
            return prefabPath;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    static bool TryCalculateBounds(MeshFilter[] filters, out Bounds bounds)
    {
        bounds = new Bounds();
        bool initialized = false;
        foreach (MeshFilter filter in filters)
        {
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null || !renderer.enabled || filter.sharedMesh == null)
                continue;
            if (!initialized)
            {
                bounds = renderer.bounds;
                initialized = true;
            }
            else
                bounds.Encapsulate(renderer.bounds);
        }
        return initialized;
    }

    static string CreateRunFolder()
    {
        Directory.CreateDirectory(OutputRoot);
        string baseName = "Run_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = OutputRoot + "/" + baseName;
        int suffix = 1;
        while (Directory.Exists(path))
            path = OutputRoot + "/" + baseName + "_" + suffix++;
        Directory.CreateDirectory(path);
        return path;
    }

    static string Sanitize(string value)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
            value = value.Replace(invalid, '_');
        return value.Replace('/', '_').Replace('\\', '_').Replace(' ', '_');
    }

    struct ChunkCoord : IEquatable<ChunkCoord>, IComparable<ChunkCoord>
    {
        public readonly int x;
        public readonly int z;

        public ChunkCoord(int x, int z) { this.x = x; this.z = z; }
        public bool Equals(ChunkCoord other) => x == other.x && z == other.z;
        public override bool Equals(object obj) => obj is ChunkCoord other && Equals(other);
        public override int GetHashCode() => (x * 397) ^ z;
        public int CompareTo(ChunkCoord other) { int compareX = x.CompareTo(other.x); return compareX != 0 ? compareX : z.CompareTo(other.z); }
    }

    sealed class ChunkData
    {
        readonly Dictionary<int, MaterialMeshData> byMaterial = new Dictionary<int, MaterialMeshData>();
        public readonly ChunkCoord coord;
        public readonly List<MaterialMeshData> materialMeshes = new List<MaterialMeshData>();
        public readonly CollisionMeshData collisionMesh = new CollisionMeshData();

        public ChunkData(ChunkCoord coord) { this.coord = coord; }

        public MaterialMeshData GetMaterialMesh(Material material)
        {
            int id = material != null ? material.GetInstanceID() : 0;
            MaterialMeshData data;
            if (!byMaterial.TryGetValue(id, out data))
            {
                data = new MaterialMeshData(material);
                byMaterial.Add(id, data);
                materialMeshes.Add(data);
            }
            return data;
        }
    }

    sealed class SourceMeshData
    {
        public readonly Mesh mesh;
        public readonly int meshId;
        public readonly int transformId;
        public readonly Vector3[] vertices;
        public readonly Vector3[] worldVertices;
        public readonly Vector3[] normals;
        public readonly Vector4[] tangents;
        public readonly Vector2[] uv;
        public readonly Vector2[] uv2;
        public readonly Color32[] colors;
        public readonly Matrix4x4 localToWorld;
        public readonly Matrix4x4 normalMatrix;

        public SourceMeshData(Transform transform, Mesh mesh)
        {
            this.mesh = mesh;
            meshId = mesh.GetInstanceID();
            transformId = transform.GetInstanceID();
            vertices = mesh.vertices;
            localToWorld = transform.localToWorldMatrix;
            normalMatrix = localToWorld.inverse.transpose;
            worldVertices = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                worldVertices[i] = localToWorld.MultiplyPoint3x4(vertices[i]);
            normals = mesh.normals;
            tangents = mesh.tangents;
            uv = mesh.uv;
            uv2 = mesh.uv2;
            colors = mesh.colors32;
        }
    }

    struct VertexKey : IEquatable<VertexKey>
    {
        readonly int mesh;
        readonly int transform;
        readonly int vertex;

        public VertexKey(int mesh, int transform, int vertex) { this.mesh = mesh; this.transform = transform; this.vertex = vertex; }
        public bool Equals(VertexKey other) => mesh == other.mesh && transform == other.transform && vertex == other.vertex;
        public override bool Equals(object obj) => obj is VertexKey other && Equals(other);
        public override int GetHashCode() => (((mesh * 397) ^ transform) * 397) ^ vertex;
    }

    sealed class CollisionMeshData
    {
        readonly Dictionary<VertexKey, int> vertexLookup = new Dictionary<VertexKey, int>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> triangles = new List<int>();

        public void AddTriangle(SourceMeshData source, int a, int b, int c, Vector3 chunkBase)
        {
            triangles.Add(AddVertex(source, a, chunkBase));
            triangles.Add(AddVertex(source, b, chunkBase));
            triangles.Add(AddVertex(source, c, chunkBase));
        }

        int AddVertex(SourceMeshData source, int index, Vector3 chunkBase)
        {
            VertexKey key = new VertexKey(source.meshId, source.transformId, index);
            int result;
            if (vertexLookup.TryGetValue(key, out result))
                return result;

            result = vertices.Count;
            vertexLookup.Add(key, result);
            vertices.Add(source.worldVertices[index] - chunkBase);
            return result;
        }

        public Mesh CreateMesh(string chunkName)
        {
            Mesh mesh = new Mesh
            {
                name = chunkName + "_Collision",
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0, false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    sealed class MaterialMeshData
    {
        readonly Dictionary<VertexKey, int> vertexLookup = new Dictionary<VertexKey, int>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector4> tangents = new List<Vector4>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Vector2> uv2 = new List<Vector2>();
        readonly List<Color32> colors = new List<Color32>();
        bool hasMissingNormals;
        bool hasMissingTangents;
        public readonly List<int> triangles = new List<int>();
        public readonly Material material;

        public MaterialMeshData(Material material) { this.material = material; }

        public void AddTriangle(SourceMeshData source, int a, int b, int c, Vector3 chunkBase)
        {
            triangles.Add(AddVertex(source, a, chunkBase));
            triangles.Add(AddVertex(source, b, chunkBase));
            triangles.Add(AddVertex(source, c, chunkBase));
        }

        int AddVertex(SourceMeshData source, int index, Vector3 chunkBase)
        {
            VertexKey key = new VertexKey(source.meshId, source.transformId, index);
            int result;
            if (vertexLookup.TryGetValue(key, out result))
                return result;

            result = vertices.Count;
            vertexLookup.Add(key, result);
            vertices.Add(source.worldVertices[index] - chunkBase);

            bool hasNormals = source.normals.Length == source.vertices.Length;
            Vector3 normal = hasNormals ? source.normalMatrix.MultiplyVector(source.normals[index]).normalized : Vector3.up;
            hasMissingNormals |= !hasNormals;
            normals.Add(normal);

            bool hasTangents = source.tangents.Length == source.vertices.Length;
            Vector3 tangentDirection = hasTangents
                ? source.localToWorld.MultiplyVector(new Vector3(source.tangents[index].x, source.tangents[index].y, source.tangents[index].z)).normalized
                : Vector3.right;
            hasMissingTangents |= !hasTangents;
            float tangentW = hasTangents ? source.tangents[index].w : 1f;
            tangents.Add(new Vector4(tangentDirection.x, tangentDirection.y, tangentDirection.z, tangentW));
            uv.Add(source.uv.Length == source.vertices.Length ? source.uv[index] : Vector2.zero);
            uv2.Add(source.uv2.Length == source.vertices.Length ? source.uv2[index] : Vector2.zero);
            colors.Add(source.colors.Length == source.vertices.Length ? source.colors[index] : new Color32(255, 255, 255, 255));
            return result;
        }

        public Mesh CreateMesh(string chunkName)
        {
            Mesh mesh = new Mesh();
            mesh.name = chunkName + "_" + (material != null ? material.name : "NoMaterial");
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv2);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, false);
            if (hasMissingNormals) mesh.RecalculateNormals();
            else mesh.SetNormals(normals);
            if (hasMissingTangents) mesh.RecalculateTangents();
            else mesh.SetTangents(tangents);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
