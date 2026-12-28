using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ManhattanChunkStreamer : MonoBehaviour
{
    [SerializeField] ManhattanChunkCatalog catalog;
    [SerializeField] Transform target;
    [SerializeField, Min(0)] int loadRadius = 1;
    [SerializeField, Min(1)] int unloadRadius = 2;
    [SerializeField, Min(0.05f)] float refreshInterval = 0.25f;
    [SerializeField] bool logChunkLoads;

    readonly Dictionary<Vector2Int, GameObject> loadedChunks = new Dictionary<Vector2Int, GameObject>();
    readonly Dictionary<Vector2Int, ResourceRequest> pendingLoads = new Dictionary<Vector2Int, ResourceRequest>();
    readonly HashSet<Vector2Int> availableChunks = new HashSet<Vector2Int>();
    float nextRefreshTime;
    Vector2Int currentCoordinate;
    bool initialized;

    public void Configure(ManhattanChunkCatalog chunkCatalog, Transform flightTarget)
    {
        catalog = chunkCatalog;
        target = flightTarget;
    }

    void Start()
    {
        if (catalog == null)
        {
            Debug.LogError("Manhattan chunk streamer has no chunk catalog.", this);
            enabled = false;
            return;
        }

        if (target == null)
        {
            AircraftFlightController aircraft = FindObjectOfType<AircraftFlightController>();
            if (aircraft != null) target = aircraft.transform;
        }
        if (target == null)
        {
            Debug.LogError("Manhattan chunk streamer could not find the aircraft to follow.", this);
            enabled = false;
            return;
        }

        if (catalog.cellSize <= 0f)
        {
            Debug.LogError("Manhattan chunk catalog has an invalid cell size.", this);
            enabled = false;
            return;
        }

        availableChunks.Clear();
        if (catalog.coordinates != null)
            foreach (Vector2Int coordinate in catalog.coordinates)
                availableChunks.Add(coordinate);

        unloadRadius = Mathf.Max(loadRadius + 1, unloadRadius);
        initialized = true;
        RefreshStreamingWindow();
        nextRefreshTime = Time.time + refreshInterval;
    }

    void Update()
    {
        if (!initialized) return;
        PollPendingLoads();
        if (Time.time < nextRefreshTime) return;
        RefreshStreamingWindow();
        nextRefreshTime = Time.time + refreshInterval;
    }

    void RefreshStreamingWindow()
    {
        if (target == null) return;
        Vector3 localTarget = transform.InverseTransformPoint(target.position);
        currentCoordinate = new Vector2Int(
            Mathf.FloorToInt((localTarget.x - catalog.gridOrigin.x) / catalog.cellSize),
            Mathf.FloorToInt((localTarget.z - catalog.gridOrigin.y) / catalog.cellSize));

        foreach (Vector2Int coordinate in availableChunks)
        {
            if (CellDistance(coordinate, currentCoordinate) <= loadRadius
                && !loadedChunks.ContainsKey(coordinate)
                && !pendingLoads.ContainsKey(coordinate))
            {
                string resourcePath = catalog.GetResourcePath(coordinate);
                pendingLoads.Add(coordinate, Resources.LoadAsync<GameObject>(resourcePath));
            }
        }

        List<Vector2Int> toUnload = null;
        foreach (KeyValuePair<Vector2Int, GameObject> pair in loadedChunks)
        {
            int distance = CellDistance(pair.Key, currentCoordinate);
            if (distance > unloadRadius)
            {
                if (toUnload == null) toUnload = new List<Vector2Int>();
                toUnload.Add(pair.Key);
            }
            else if (pair.Value != null && pair.Value.activeSelf != (distance <= loadRadius))
            {
                pair.Value.SetActive(distance <= loadRadius);
            }
        }

        if (toUnload == null) return;
        foreach (Vector2Int coordinate in toUnload)
        {
            GameObject chunk = loadedChunks[coordinate];
            loadedChunks.Remove(coordinate);
            if (chunk != null) Destroy(chunk);
            if (logChunkLoads) Debug.Log($"Unloaded Manhattan chunk {coordinate.x},{coordinate.y}.", this);
        }
        Resources.UnloadUnusedAssets();
    }

    void PollPendingLoads()
    {
        List<Vector2Int> completed = null;
        bool releasedUnusedAsset = false;
        foreach (KeyValuePair<Vector2Int, ResourceRequest> pair in pendingLoads)
        {
            ResourceRequest request = pair.Value;
            if (request == null || !request.isDone) continue;
            if (completed == null) completed = new List<Vector2Int>();
            completed.Add(pair.Key);

            GameObject prefab = request.asset as GameObject;
            if (prefab == null)
            {
                Debug.LogError($"Could not load Manhattan chunk resource '{catalog.GetResourcePath(pair.Key)}'.", this);
                continue;
            }

            if (CellDistance(pair.Key, currentCoordinate) > loadRadius)
            {
                releasedUnusedAsset = true;
                continue;
            }

            GameObject instance = Instantiate(prefab, transform, false);
            instance.name = prefab.name;
            instance.transform.localPosition = new Vector3(
                catalog.gridOrigin.x + pair.Key.x * catalog.cellSize,
                0f,
                catalog.gridOrigin.y + pair.Key.y * catalog.cellSize);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            loadedChunks.Add(pair.Key, instance);
            if (logChunkLoads) Debug.Log($"Loaded Manhattan chunk {pair.Key.x},{pair.Key.y}.", this);
        }

        if (completed != null)
            foreach (Vector2Int coordinate in completed)
                pendingLoads.Remove(coordinate);
        if (releasedUnusedAsset)
            Resources.UnloadUnusedAssets();
    }

    static int CellDistance(Vector2Int a, Vector2Int b)
    {
        return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
    }
}
