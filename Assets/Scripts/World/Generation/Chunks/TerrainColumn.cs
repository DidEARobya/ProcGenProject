// Everything voxel generation needs about one x, z column, worked out once per column
public readonly struct TerrainColumn
{
    public readonly int Height;
    public readonly BiomeData Biome;

    public TerrainColumn(int height, BiomeData biome)
    {
        Height = height;
        Biome = biome;
    }
}
