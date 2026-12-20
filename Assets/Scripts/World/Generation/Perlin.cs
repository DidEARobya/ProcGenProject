using System.Collections;
using System.Collections.Generic;
using System.Xml.Schema;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;

public static class Perlin
{
    public static float GetVegetationZoneNoise(Vector2Int position, float offset, float scale)
    {
        WorldData worldData = WorldManager.Instance.WorldData;

        float xSample = (((position.x + 0.1f) / worldData.ChunkWidth) * scale) + 5000 + offset;
        float ySample = (((position.y + 0.1f) / worldData.ChunkWidth) * scale) + 5000 + offset;

        return Mathf.PerlinNoise(xSample, ySample);
    }
    public static float GetVegetationDensityNoise(Vector2Int position, float offset, float scale)
    {
        WorldData worldData = WorldManager.Instance.WorldData;

        float xSample = (((position.x + 0.1f) / worldData.ChunkWidth) * scale) + 2500 + offset;
        float ySample = (((position.y + 0.1f) / worldData.ChunkWidth) * scale) + 2500 + offset;

        return Mathf.PerlinNoise(xSample, ySample);
    }
    public static bool Get3DPerlin(Vector3 position, float offset, float scale, float threshold)
    {
        float x = (position.x + offset + 0.1f) * scale;
        float y = (position.y + offset + 0.1f) * scale;
        float z = (position.z + offset + 0.1f) * scale;

        float ab = Mathf.PerlinNoise(x, y);
        float bc = Mathf.PerlinNoise(y, z);
        float ac = Mathf.PerlinNoise(x, z);
        float ba = Mathf.PerlinNoise(y, x);
        float cb = Mathf.PerlinNoise(z, y);
        float ca = Mathf.PerlinNoise(z, x);

        if (((ab + bc + ac + ba + cb + ca) / 6) > threshold)
        {
            return true;
        }

        return false;
    }
}

/*public static float GetContinentalness(Vector2Int position)
{
    float worldSize = WorldManager.instance.worldData.worldSizeInVoxels;

    float mapHalfWorld = worldSize / 2;

    float x = position.x - mapHalfWorld;
    float y = position.y - mapHalfWorld;

    float distance = new Vector2(x, y).magnitude;

    float percentage = (distance / worldSize);
    percentage = Mathf.Clamp(percentage, 0, 1);

    return Mathf.Lerp(1, -1, percentage);
}

public static float GetPV(Vector2Int position, float noise)
{
    float highVal;
    float lowVal;
    float val;
    float total;
    float percentage;

    if (noise < -0.6f)
    {
        lowVal = Mathf.Abs(-1);
        highVal = Mathf.Abs(-0.6f);
        val = Mathf.Abs(noise);

        total = lowVal + highVal;

        percentage = val / total;

        return Mathf.Lerp(lowVal, highVal, percentage);
    }

    if (noise < 0.75f)
    {
        lowVal = Mathf.Abs(-0.6f);
        highVal = 0.4f;
        val = Mathf.Abs(noise);

        total = lowVal + highVal;

        percentage = val / total;

        return Mathf.Lerp(lowVal, highVal, percentage);

    }

    lowVal = 0.4f;
    highVal = 1f;
    val = Mathf.Abs(noise);

    total = lowVal + highVal;

    percentage = val / total;

    return Mathf.Lerp(lowVal, highVal, percentage);
}*/
