// Local changes to the terrain shape, such as a biome's, applied on top of the shared noise layers
public readonly struct TerrainModifiers
{
    public static readonly TerrainModifiers Neutral = new TerrainModifiers(0f, 1f, 1f);

    // Blocks added to land, faded out towards the coast
    public readonly float HeightOffset;

    // Multipliers on the small hills and the mountain ranges
    public readonly float HillScale;
    public readonly float MountainScale;

    public TerrainModifiers(float heightOffset, float hillScale, float mountainScale)
    {
        HeightOffset = heightOffset;
        HillScale = hillScale;
        MountainScale = mountainScale;
    }
}

// Supplies terrain changes for a climate, so the terrain generator needs no knowledge of biomes
public interface ITerrainModifierSource
{
    TerrainModifiers GetModifiers(float temperature, float humidity);
}
