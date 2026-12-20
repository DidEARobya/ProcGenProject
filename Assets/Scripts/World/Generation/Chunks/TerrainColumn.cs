// Everything voxel generation needs about one x, z column, worked out once per column
public readonly struct TerrainColumn
{
    public readonly int Height;
    public readonly BiomeDefinition Biome;
    public readonly SurfaceLayer Surface;

    public TerrainColumn(int height, BiomeDefinition biome, SurfaceLayer surface)
    {
        Height = height;
        Biome = biome;
        Surface = surface;
    }
}
