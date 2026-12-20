public static class BiomeSelector
{
    // The first biome whose ranges contain the point, or the nearest one so gaps between ranges never fall back to a default
    public static int Select(BiomeData[] biomes, float temperature, float elevation)
    {
        int bestIndex = 0;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < biomes.Length; i++)
        {
            BiomeData biome = biomes[i];

            float temperatureGap = DistanceOutside(temperature, biome.tempMin, biome.tempMax);
            float elevationGap = DistanceOutside(elevation, biome.heightMin, biome.heightMax);
            float distance = (temperatureGap * temperatureGap) + (elevationGap * elevationGap);

            if (distance == 0f)
            {
                return i;
            }

            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private static float DistanceOutside(float value, float min, float max)
    {
        if (value < min)
        {
            return min - value;
        }

        if (value > max)
        {
            return value - max;
        }

        return 0f;
    }
}
