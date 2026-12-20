public static class BiomeSelector
{
    // The first biome whose climate ranges contain the point, or the nearest one so gaps between ranges never fall back to a default
    public static int Select(BiomeDefinition[] biomes, float temperature, float humidity)
    {
        int bestIndex = 0;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < biomes.Length; i++)
        {
            BiomeDefinition biome = biomes[i];

            float temperatureGap = biome.Temperature.DistanceOutside(temperature);
            float humidityGap = biome.Humidity.DistanceOutside(humidity);
            float distance = (temperatureGap * temperatureGap) + (humidityGap * humidityGap);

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
}
