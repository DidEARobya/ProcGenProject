using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class Structures
{
    // Names used by biome files, index matches GenerateVegetation
    public static readonly string[] VegetationTypes = { "Tree", "Cactus" };

    // -1 when the name is unknown
    public static int GetVegetationIndex(string typeName)
    {
        for (int i = 0; i < VegetationTypes.Length; i++)
        {
            if (string.Equals(VegetationTypes[i], typeName, System.StringComparison.OrdinalIgnoreCase) == true)
            {
                return i;
            }
        }

        return -1;
    }

    public static Queue<VoxelMod> GenerateVegetation(int index, Vector3Int position, int minHeight, int maxHeight, int seed)
    {
        switch (index)
        {
            case 0:
                return MakeTree(position, minHeight, maxHeight, seed);
            case 1:
                return MakeCacti(position, minHeight, maxHeight, seed);
        }

        return new Queue<VoxelMod>();
    }
    public static Queue<VoxelMod> MakeTree(Vector3Int position, int minHeight, int maxHeight, int seed)
    {
        Queue<VoxelMod> queue = new Queue<VoxelMod>();

        int height = SeedUtility.HashRange(position.x, position.z, seed, minHeight, maxHeight);

        for (int x = -1; x < 2; x++)
        {
            for (int y = -1; y < 4; y++)
            {
                for (int z = -1; z < 2; z++)
                {
                    queue.Enqueue(new VoxelMod(new Vector3Int(position.x + x, position.y + height + y, position.z + z), 6));
                }
            }
        }

        for (int i = 1; i <= height; i++)
        {
            queue.Enqueue(new VoxelMod(new Vector3Int(position.x, position.y + i, position.z), 5));
        }

        return queue;
    }
    public static Queue<VoxelMod> MakeCacti(Vector3Int position, int minHeight, int maxHeight, int seed)
    {
        Queue<VoxelMod> queue = new Queue<VoxelMod>();

        int height = SeedUtility.HashRange(position.x, position.z, seed, minHeight, maxHeight);

        for (int i = 1; i <= height; i++)
        {
            queue.Enqueue(new VoxelMod(new Vector3Int(position.x, position.y + i, position.z), 7));
        }

        return queue;
    }
}
