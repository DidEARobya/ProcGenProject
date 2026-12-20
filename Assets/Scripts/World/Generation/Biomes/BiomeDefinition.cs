using System;
using UnityEngine;

// One biome, loaded from StreamingAssets/Biomes. Blocks are named, then resolved to IDs once at load
[Serializable]
public class BiomeDefinition
{
    public string Name = "Biome";

    public FloatRange Temperature = new FloatRange(-1f, 1f);
    public FloatRange Humidity = new FloatRange(-1f, 1f);

    public BiomeTerrain Terrain = new BiomeTerrain();

    public string SurfaceBlock = "Grass";
    public string SubsurfaceBlock = "Dirt";

    public BiomeVegetation Vegetation = new BiomeVegetation();
    public LodeDefinition[] Lodes = new LodeDefinition[0];

    [NonSerialized]
    public int SurfaceBlockId;
    [NonSerialized]
    public int SubsurfaceBlockId;

    public void Validate(int worldHeight, Func<string, int> resolveBlock)
    {
        string context = "Biome '" + Name + "'";

        Temperature = Temperature.Validated(-1f, 1f, context + " Temperature");
        Humidity = Humidity.Validated(-1f, 1f, context + " Humidity");

        if (Terrain == null)
        {
            Terrain = new BiomeTerrain();
        }

        Terrain.Validate(context);

        SurfaceBlockId = ResolveBlock(SurfaceBlock, resolveBlock, context + " SurfaceBlock");
        SubsurfaceBlockId = ResolveBlock(SubsurfaceBlock, resolveBlock, context + " SubsurfaceBlock");

        if (Vegetation == null)
        {
            Vegetation = new BiomeVegetation();
        }

        Vegetation.Validate(context);

        if (Lodes == null)
        {
            Lodes = new LodeDefinition[0];
        }

        for (int i = 0; i < Lodes.Length; i++)
        {
            Lodes[i].Validate(worldHeight, resolveBlock, context);
        }
    }

    // Unknown names fall back to stone so the world still generates
    private static int ResolveBlock(string blockName, Func<string, int> resolveBlock, string context)
    {
        int id = resolveBlock(blockName);

        if (id < 0)
        {
            Debug.LogError("BiomeLoader: " + context + " names unknown block '" + blockName + "', using Stone");
            return BlockIds.Stone;
        }

        return id;
    }

    public static float ClampLogged(float value, float min, float max, string name)
    {
        float clamped = Mathf.Clamp(value, min, max);

        if (clamped != value)
        {
            Debug.LogWarning("BiomeLoader: " + name + " " + value + " is outside " + min + " to " + max + ", using " + clamped);
        }

        return clamped;
    }

    public static int ClampLogged(int value, int min, int max, string name)
    {
        int clamped = Mathf.Clamp(value, min, max);

        if (clamped != value)
        {
            Debug.LogWarning("BiomeLoader: " + name + " " + value + " is outside " + min + " to " + max + ", using " + clamped);
        }

        return clamped;
    }
}

[Serializable]
public struct FloatRange
{
    public float Min;
    public float Max;

    public FloatRange(float min, float max)
    {
        Min = min;
        Max = max;
    }

    // How far the value lies outside the range, 0 when inside
    public float DistanceOutside(float value)
    {
        if (value < Min)
        {
            return Min - value;
        }

        if (value > Max)
        {
            return value - Max;
        }

        return 0f;
    }

    public FloatRange Validated(float limitMin, float limitMax, string name)
    {
        FloatRange range = new FloatRange(BiomeDefinition.ClampLogged(Min, limitMin, limitMax, name + ".Min"), BiomeDefinition.ClampLogged(Max, limitMin, limitMax, name + ".Max"));

        if (range.Min > range.Max)
        {
            Debug.LogWarning("BiomeLoader: " + name + " Min is above Max, swapping them");
            range = new FloatRange(range.Max, range.Min);
        }

        return range;
    }
}

[Serializable]
public class BiomeTerrain
{
    // Blocks added to this biome's land, blended with neighbouring biomes
    public float HeightOffset = 0f;

    // Multipliers on the small hills and the mountain ranges
    public float HillScale = 1f;
    public float MountainScale = 1f;

    public void Validate(string context)
    {
        string name = context + " Terrain";

        HeightOffset = BiomeDefinition.ClampLogged(HeightOffset, -16f, 32f, name + ".HeightOffset");
        HillScale = BiomeDefinition.ClampLogged(HillScale, 0f, 3f, name + ".HillScale");
        MountainScale = BiomeDefinition.ClampLogged(MountainScale, 0f, 2f, name + ".MountainScale");
    }
}

[Serializable]
public class BiomeVegetation
{
    public bool Enabled = false;
    public string Type = "Tree";

    public float ZoneScale = 0.01f;
    public float ZoneThreshold = 0.5f;
    public float DensityScale = 10f;
    public float DensityThreshold = 0.9f;

    public int MinSize = 5;
    public int MaxSize = 12;

    [NonSerialized]
    public int TypeIndex;

    public void Validate(string context)
    {
        string name = context + " Vegetation";

        ZoneScale = BiomeDefinition.ClampLogged(ZoneScale, 0.001f, 10f, name + ".ZoneScale");
        ZoneThreshold = BiomeDefinition.ClampLogged(ZoneThreshold, 0f, 1f, name + ".ZoneThreshold");
        DensityScale = BiomeDefinition.ClampLogged(DensityScale, 0.001f, 10f, name + ".DensityScale");
        DensityThreshold = BiomeDefinition.ClampLogged(DensityThreshold, 0f, 1f, name + ".DensityThreshold");
        MinSize = BiomeDefinition.ClampLogged(MinSize, 1, 24, name + ".MinSize");
        MaxSize = BiomeDefinition.ClampLogged(MaxSize, MinSize, 24, name + ".MaxSize");

        if (Enabled == false)
        {
            return;
        }

        TypeIndex = Structures.GetVegetationIndex(Type);

        if (TypeIndex < 0)
        {
            Debug.LogError("BiomeLoader: " + name + " has unknown Type '" + Type + "', vegetation disabled. Known types: " + string.Join(", ", Structures.VegetationTypes));
            Enabled = false;
        }
    }
}

[Serializable]
public class LodeDefinition
{
    public string Name = "Lode";
    public string Block = "Air";

    public int MinHeight = 2;
    public int MaxHeight = 255;

    public float Scale = 0.1f;
    public float Threshold = 0.6f;
    public float Offset = 0f;

    [NonSerialized]
    public int BlockId;
    [NonSerialized]
    public bool IsValid;

    public void Validate(int worldHeight, Func<string, int> resolveBlock, string context)
    {
        string name = context + " Lode '" + Name + "'";

        MinHeight = BiomeDefinition.ClampLogged(MinHeight, 0, worldHeight - 1, name + ".MinHeight");
        MaxHeight = BiomeDefinition.ClampLogged(MaxHeight, MinHeight, worldHeight - 1, name + ".MaxHeight");
        Scale = BiomeDefinition.ClampLogged(Scale, 0.001f, 1f, name + ".Scale");
        Threshold = BiomeDefinition.ClampLogged(Threshold, 0f, 1f, name + ".Threshold");

        BlockId = resolveBlock(Block);
        IsValid = BlockId >= 0;

        if (IsValid == false)
        {
            Debug.LogError("BiomeLoader: " + name + " names unknown block '" + Block + "', lode disabled");
        }
    }
}
