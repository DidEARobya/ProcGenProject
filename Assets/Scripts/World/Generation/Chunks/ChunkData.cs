using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChunkData
{
    ChunkLoader chunkLoader;
    public ChunkVector mapPosition;
    public Vector3Int position;

    public int width;
    public int height;

    public int[,,] voxelMap;
    public bool isLoaded;

    public ChunkData(ChunkVector mapPos, int _width, int _height)
    {
        chunkLoader = ChunkLoader.instance;

        mapPosition = mapPos;

        width = _width;
        height = _height;

        voxelMap = new int[width, height, width];
    }

    public int[,,] PopulateVoxelMap()
    {
        if (voxelMap == null)
        {
            return null;
        }

        // Height and biome depend only on x and z, so work them out once per column
        TerrainColumn[,] columns = new TerrainColumn[width, width];

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < width; z++)
            {
                columns[x, z] = chunkLoader.GetColumn(new Vector2Int(position.x + x, position.z + z));
            }
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < width; z++)
                {
                    voxelMap[x, y, z] = chunkLoader.GenerateVoxel(new Vector3Int(x, y, z) + position, columns[x, z]);
                }
            }
        }

        isLoaded = true;
        return voxelMap;
    }
}
