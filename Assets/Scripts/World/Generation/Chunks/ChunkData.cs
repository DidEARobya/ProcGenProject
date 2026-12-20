using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChunkData
{
    private ChunkLoader _ChunkLoader;
    public ChunkVector MapPosition;
    public Vector3Int Position;

    public int Width;
    public int Height;

    public int[,,] VoxelMap;
    public bool IsLoaded;

    public ChunkData(ChunkVector mapPos, int width, int height)
    {
        _ChunkLoader = ChunkLoader.Instance;

        MapPosition = mapPos;

        Width = width;
        Height = height;

        VoxelMap = new int[Width, Height, Width];
    }

    public int[,,] PopulateVoxelMap()
    {
        if (VoxelMap == null)
        {
            return null;
        }

        // Height and biome depend only on x and z, so work them out once per column
        TerrainColumn[,] columns = new TerrainColumn[Width, Width];

        _ChunkLoader.FillColumns(Position, columns);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Width; z++)
                {
                    VoxelMap[x, y, z] = _ChunkLoader.GenerateVoxel(new Vector3Int(x, y, z) + Position, columns[x, z]);
                }
            }
        }

        IsLoaded = true;
        return VoxelMap;
    }
}
