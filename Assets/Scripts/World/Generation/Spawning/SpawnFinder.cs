using UnityEngine;

public interface ITerrainSurface
{
    int GetSurfaceHeight(Vector2Int column);
    bool IsUnderWater(Vector2Int column);
    bool HasVegetation(Vector2Int column);
}

public static class SpawnFinder
{
    // Leaves reach one block out from a trunk, so keep trunks two away
    private const int VegetationClearance = 2;

    // The player's collision box touches its own column and the next one in +x and +z
    private const int FootprintSize = 2;

    // A one block step only meets the player's feet, anything higher would be at head height
    private const int MaxStepUp = 1;

    // Returns the block the player's feet occupy, standing on the nearest valid surface to the centre
    public static Vector3Int FindSpawn(ITerrainSurface terrain, Vector2Int centre, int maxRadius)
    {
        Vector2Int bestColumn = centre;
        float bestDistance = float.MaxValue;

        for (int radius = 0; radius <= maxRadius; radius++)
        {
            // No column in this ring or beyond can be closer than the best found
            if (radius > bestDistance)
            {
                break;
            }

            for (int x = -radius; x <= radius; x++)
            {
                for (int z = -radius; z <= radius; z++)
                {
                    bool isOnRing = Mathf.Abs(x) == radius || Mathf.Abs(z) == radius;

                    if (isOnRing == false)
                    {
                        continue;
                    }

                    float distance = Mathf.Sqrt((x * x) + (z * z));

                    if (distance >= bestDistance)
                    {
                        continue;
                    }

                    Vector2Int column = centre + new Vector2Int(x, z);

                    if (IsValidSpawn(terrain, column) == true)
                    {
                        bestColumn = column;
                        bestDistance = distance;
                    }
                }
            }
        }

        if (bestDistance == float.MaxValue)
        {
            Debug.LogWarning("SpawnFinder: no valid spawn within " + maxRadius + " blocks of the centre, using the centre column");
        }

        return new Vector3Int(bestColumn.x, terrain.GetSurfaceHeight(bestColumn) + 1, bestColumn.y);
    }

    private static bool IsValidSpawn(ITerrainSurface terrain, Vector2Int column)
    {
        if (terrain.IsUnderWater(column) == true)
        {
            return false;
        }

        int height = terrain.GetSurfaceHeight(column);

        for (int x = 0; x < FootprintSize; x++)
        {
            for (int z = 0; z < FootprintSize; z++)
            {
                if (terrain.GetSurfaceHeight(column + new Vector2Int(x, z)) > height + MaxStepUp)
                {
                    return false;
                }
            }
        }

        for (int x = -VegetationClearance; x <= VegetationClearance; x++)
        {
            for (int z = -VegetationClearance; z <= VegetationClearance; z++)
            {
                if (terrain.HasVegetation(column + new Vector2Int(x, z)) == true)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
