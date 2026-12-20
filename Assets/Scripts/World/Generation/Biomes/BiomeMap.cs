using UnityEngine;

// Picks biomes from climate and blends their terrain values near borders. Read only after construction, so safe across threads
public class BiomeMap : ITerrainModifierSource
{
    private readonly BiomeDefinition[] _Biomes;
    private readonly float _BlendWidth;
    private readonly float _BorderJitter;

    public BiomeMap(BiomeDefinition[] biomes, float blendWidth, float borderJitter)
    {
        _Biomes = biomes;
        _BlendWidth = Mathf.Max(0.0001f, blendWidth);
        _BorderJitter = borderJitter;
    }

    // Surface noise wobbles the climate slightly, so borders look ragged up close
    public BiomeDefinition Select(float temperature, float humidity, float surfaceNoise)
    {
        float jitter = surfaceNoise * _BorderJitter;

        return _Biomes[BiomeSelector.Select(_Biomes, temperature + jitter, humidity - jitter)];
    }

    // Each biome weighs 1 inside its climate ranges, fading to 0 over the blend width outside them
    public TerrainModifiers GetModifiers(float temperature, float humidity)
    {
        float totalWeight = 0f;
        float heightOffset = 0f;
        float hillScale = 0f;
        float mountainScale = 0f;

        for (int i = 0; i < _Biomes.Length; i++)
        {
            BiomeDefinition biome = _Biomes[i];

            float temperatureGap = biome.Temperature.DistanceOutside(temperature);
            float humidityGap = biome.Humidity.DistanceOutside(humidity);
            float distance = Mathf.Sqrt((temperatureGap * temperatureGap) + (humidityGap * humidityGap));

            if (distance >= _BlendWidth)
            {
                continue;
            }

            float weight = 1f - Mathf.SmoothStep(0f, 1f, distance / _BlendWidth);
            BiomeTerrain terrain = biome.Terrain;

            totalWeight += weight;
            heightOffset += terrain.HeightOffset * weight;
            hillScale += terrain.HillScale * weight;
            mountainScale += terrain.MountainScale * weight;
        }

        // Only in a gap wider than the blend width between biome ranges
        if (totalWeight <= 0f)
        {
            BiomeTerrain nearest = _Biomes[BiomeSelector.Select(_Biomes, temperature, humidity)].Terrain;
            return new TerrainModifiers(nearest.HeightOffset, nearest.HillScale, nearest.MountainScale);
        }

        return new TerrainModifiers(heightOffset / totalWeight, hillScale / totalWeight, mountainScale / totalWeight);
    }
}
