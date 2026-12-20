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
    private const int _VegetationClearance = 2;

    // The player's collision box touches its own column and the next one in +x and +z
    private const int _FootprintSize = 2;

    // A one block step only meets the player's feet, anything higher would be at head height
    private const int _MaxStepUp = 1;

    // Distance between columns checked while looking for land far out at sea
    private const int _LandSearchStep = 16;

    // Returns the block the player's feet occupy, standing on the nearest valid surface to the centre
    public static Vector3Int FindSpawn(ITerrainSurface terrain, Vector2Int centre, int maxRadius, int landSearchRadius)
    {
        if (TryFindNearest(terrain, centre, maxRadius, out Vector2Int column) == true)
        {
            return GetFeetPosition(terrain, column);
        }

        // Out at sea, so jump to the nearest land and search around it instead
        if (TryFindLand(terrain, centre, landSearchRadius, out Vector2Int land) == true && TryFindNearest(terrain, land, maxRadius, out column) == true)
        {
            return GetFeetPosition(terrain, column);
        }

        Debug.LogWarning("SpawnFinder: no valid spawn within " + landSearchRadius + " blocks of the centre, using the centre column");
        return GetFeetPosition(terrain, centre);
    }

    private static Vector3Int GetFeetPosition(ITerrainSurface terrain, Vector2Int column)
    {
        return new Vector3Int(column.x, terrain.GetSurfaceHeight(column) + 1, column.y);
    }

    private static bool TryFindNearest(ITerrainSurface terrain, Vector2Int centre, int maxRadius, out Vector2Int bestColumn)
    {
        bestColumn = centre;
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

        return bestDistance != float.MaxValue;
    }

    // Coarse rings outward, returning the first dry column found
    private static bool TryFindLand(ITerrainSurface terrain, Vector2Int centre, int maxRadius, out Vector2Int land)
    {
        land = centre;

        for (int radius = _LandSearchStep; radius <= maxRadius; radius += _LandSearchStep)
        {
            for (int x = -radius; x <= radius; x += _LandSearchStep)
            {
                for (int z = -radius; z <= radius; z += _LandSearchStep)
                {
                    bool isOnRing = Mathf.Abs(x) == radius || Mathf.Abs(z) == radius;

                    if (isOnRing == false)
                    {
                        continue;
                    }

                    Vector2Int column = centre + new Vector2Int(x, z);

                    if (terrain.IsUnderWater(column) == false)
                    {
                        land = column;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool IsValidSpawn(ITerrainSurface terrain, Vector2Int column)
    {
        if (terrain.IsUnderWater(column) == true)
        {
            return false;
        }

        int height = terrain.GetSurfaceHeight(column);

        for (int x = 0; x < _FootprintSize; x++)
        {
            for (int z = 0; z < _FootprintSize; z++)
            {
                if (terrain.GetSurfaceHeight(column + new Vector2Int(x, z)) > height + _MaxStepUp)
                {
                    return false;
                }
            }
        }

        for (int x = -_VegetationClearance; x <= _VegetationClearance; x++)
        {
            for (int z = -_VegetationClearance; z <= _VegetationClearance; z++)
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
