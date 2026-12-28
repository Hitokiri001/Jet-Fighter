using UnityEngine;

[CreateAssetMenu(menuName = "Jet Fighter/Manhattan Chunk Catalog", fileName = "Manhattan_Chunk_Catalog")]
public sealed class ManhattanChunkCatalog : ScriptableObject
{
    public float cellSize = 1024f;
    public Vector2 gridOrigin;
    public Vector3 centeredCitySize;
    public Vector2Int[] coordinates = new Vector2Int[0];
    public string resourcesFolder = "Manhattan/Chunks";

    public string GetResourcePath(Vector2Int coordinate)
    {
        return $"{resourcesFolder}/Chunk_X{coordinate.x:D2}_Z{coordinate.y:D2}";
    }
}
