using System;
using UnityEngine;

// Terrain shape tuning, loaded from StreamingAssets/Terrain/TerrainSettings.json
[Serializable]
public class TerrainSettings
{
    // Space left above the highest surface for trees
    public const int StructureHeadroom = 20;

    public int SeaLevel = 62;
    public int MinSurfaceHeight = 8;
    public int SoftCapStart = 190;
    public int MaxSurfaceHeight = 232;

    public DomainWarpSettings Warp = new DomainWarpSettings();

    // Large scale land and ocean, mapped to a base height
    public NoiseLayerSettings Continentalness = new NoiseLayerSettings("FBm", 0.0007f, 5);
    public CurvePoint[] ContinentalnessCurve =
    {
        new CurvePoint(-1.0f, 24f),
        new CurvePoint(-0.55f, 32f),
        new CurvePoint(-0.3f, 46f),
        new CurvePoint(-0.16f, 57f),
        new CurvePoint(-0.08f, 61f),
        new CurvePoint(0.0f, 64f),
        new CurvePoint(0.2f, 71f),
        new CurvePoint(0.45f, 80f),
        new CurvePoint(1.0f, 92f)
    };

    // How mountainous an area is, mapped to a 0 to 1 mountain strength
    public NoiseLayerSettings Erosion = new NoiseLayerSettings("FBm", 0.0012f, 3);
    public CurvePoint[] ErosionCurve =
    {
        new CurvePoint(-1.0f, 1.0f),
        new CurvePoint(-0.3f, 0.95f),
        new CurvePoint(0.0f, 0.55f),
        new CurvePoint(0.25f, 0.2f),
        new CurvePoint(0.45f, 0.0f)
    };

    // Ridged noise for mountain ranges, mapped to blocks above the base height at full strength
    public NoiseLayerSettings Peaks = new NoiseLayerSettings("Ridged", 0.0022f, 4) { Gain = 0.45f };
    public CurvePoint[] PeaksCurve =
    {
        new CurvePoint(-1.0f, -10f),
        new CurvePoint(-0.2f, -4f),
        new CurvePoint(0.1f, 2f),
        new CurvePoint(0.35f, 16f),
        new CurvePoint(0.55f, 42f),
        new CurvePoint(0.75f, 80f),
        new CurvePoint(0.9f, 102f),
        new CurvePoint(1.0f, 112f)
    };

    // Continentalness where mountains start, and where they reach full height
    public float MountainLandStart = -0.02f;
    public float MountainLandFull = 0.18f;

    // Small hills on top of everything
    public NoiseLayerSettings Detail = new NoiseLayerSettings("FBm", 0.012f, 4);
    public float DetailAmplitude = 6f;

    // Share of the hill height kept on flat land
    public float DetailFlatScale = 0.35f;

    // Climate, -1 to 1 after contrast. Biomes are picked from temperature and humidity
    public NoiseLayerSettings Temperature = new NoiseLayerSettings("FBm", 0.0009f, 3);
    public float TemperatureContrast = 1.6f;
    public NoiseLayerSettings Humidity = new NoiseLayerSettings("FBm", 0.0008f, 3);
    public float HumidityContrast = 1.6f;

    // Climate distance over which neighbouring biomes blend their terrain
    public float BiomeBlendWidth = 0.15f;

    // Climate wobble used when picking a biome, so borders are not smooth curves
    public float BiomeBorderJitter = 0.04f;

    // Fine noise that roughens the shore, snow line, dirt depth and biome borders
    public NoiseLayerSettings SurfaceNoise = new NoiseLayerSettings("FBm", 0.04f, 2);

    public SurfaceRuleSettings Surface = new SurfaceRuleSettings();

    // Continentalness shift applied at the menu's lowest and highest ocean amount
    public float OceanShiftRange = 0.3f;

    // Clamps every value to a range that generates sensible terrain, logging anything changed
    public void Validate(int worldHeight)
    {
        SeaLevel = ClampLogged(SeaLevel, 16, worldHeight - 64, nameof(SeaLevel));
        MinSurfaceHeight = ClampLogged(MinSurfaceHeight, 1, SeaLevel - 1, nameof(MinSurfaceHeight));
        MaxSurfaceHeight = ClampLogged(MaxSurfaceHeight, SeaLevel + 8, worldHeight - StructureHeadroom, nameof(MaxSurfaceHeight));
        SoftCapStart = ClampLogged(SoftCapStart, SeaLevel + 1, MaxSurfaceHeight - 1, nameof(SoftCapStart));

        if (Warp == null)
        {
            Warp = new DomainWarpSettings();
        }

        Warp.Validate();

        Continentalness = NoiseLayerSettings.ValidateLayer(Continentalness, nameof(Continentalness));
        Erosion = NoiseLayerSettings.ValidateLayer(Erosion, nameof(Erosion));
        Peaks = NoiseLayerSettings.ValidateLayer(Peaks, nameof(Peaks));
        Detail = NoiseLayerSettings.ValidateLayer(Detail, nameof(Detail));
        Temperature = NoiseLayerSettings.ValidateLayer(Temperature, nameof(Temperature));
        Humidity = NoiseLayerSettings.ValidateLayer(Humidity, nameof(Humidity));
        SurfaceNoise = NoiseLayerSettings.ValidateLayer(SurfaceNoise, nameof(SurfaceNoise));

        ContinentalnessCurve = CurvePoint.ValidateCurve(ContinentalnessCurve, MinSurfaceHeight, MaxSurfaceHeight, nameof(ContinentalnessCurve));
        ErosionCurve = CurvePoint.ValidateCurve(ErosionCurve, 0f, 1f, nameof(ErosionCurve));
        PeaksCurve = CurvePoint.ValidateCurve(PeaksCurve, -64f, worldHeight, nameof(PeaksCurve));

        MountainLandStart = ClampLogged(MountainLandStart, -1f, 0.95f, nameof(MountainLandStart));
        MountainLandFull = ClampLogged(MountainLandFull, MountainLandStart + 0.05f, 1f, nameof(MountainLandFull));

        DetailAmplitude = ClampLogged(DetailAmplitude, 0f, 32f, nameof(DetailAmplitude));
        DetailFlatScale = ClampLogged(DetailFlatScale, 0f, 1f, nameof(DetailFlatScale));
        TemperatureContrast = ClampLogged(TemperatureContrast, 0.5f, 4f, nameof(TemperatureContrast));
        HumidityContrast = ClampLogged(HumidityContrast, 0.5f, 4f, nameof(HumidityContrast));
        BiomeBlendWidth = ClampLogged(BiomeBlendWidth, 0.01f, 1f, nameof(BiomeBlendWidth));
        BiomeBorderJitter = ClampLogged(BiomeBorderJitter, 0f, 0.3f, nameof(BiomeBorderJitter));
        OceanShiftRange = ClampLogged(OceanShiftRange, 0f, 0.6f, nameof(OceanShiftRange));

        if (Surface == null)
        {
            Surface = new SurfaceRuleSettings();
        }

        Surface.Validate(SeaLevel, MaxSurfaceHeight);
    }

    public static int ClampLogged(int value, int min, int max, string name)
    {
        int clamped = Mathf.Clamp(value, min, max);

        if (clamped != value)
        {
            Debug.LogWarning("TerrainSettings: " + name + " " + value + " is outside " + min + " to " + max + ", using " + clamped);
        }

        return clamped;
    }

    public static float ClampLogged(float value, float min, float max, string name)
    {
        float clamped = Mathf.Clamp(value, min, max);

        if (clamped != value)
        {
            Debug.LogWarning("TerrainSettings: " + name + " " + value + " is outside " + min + " to " + max + ", using " + clamped);
        }

        return clamped;
    }
}

[Serializable]
public class NoiseLayerSettings
{
    public const string FractalFBm = "FBm";
    public const string FractalRidged = "Ridged";
    public const string FractalNone = "None";

    public string FractalType = FractalFBm;
    public float Frequency = 0.01f;
    public int Octaves = 4;
    public float Lacunarity = 2f;
    public float Gain = 0.5f;

    // Above 0, rough areas get rougher and smooth areas smoother
    public float WeightedStrength = 0f;

    public NoiseLayerSettings()
    {
    }

    public NoiseLayerSettings(string fractalType, float frequency, int octaves)
    {
        FractalType = fractalType;
        Frequency = frequency;
        Octaves = octaves;
    }

    public static NoiseLayerSettings ValidateLayer(NoiseLayerSettings layer, string name)
    {
        if (layer == null)
        {
            Debug.LogWarning("TerrainSettings: " + name + " is missing, using defaults");
            layer = new NoiseLayerSettings();
        }

        if (layer.FractalType != FractalFBm && layer.FractalType != FractalRidged && layer.FractalType != FractalNone)
        {
            Debug.LogWarning("TerrainSettings: " + name + " fractal type '" + layer.FractalType + "' is unknown, using FBm");
            layer.FractalType = FractalFBm;
        }

        layer.Frequency = TerrainSettings.ClampLogged(layer.Frequency, 0.0001f, 0.1f, name + ".Frequency");
        layer.Octaves = TerrainSettings.ClampLogged(layer.Octaves, 1, 8, name + ".Octaves");
        layer.Lacunarity = TerrainSettings.ClampLogged(layer.Lacunarity, 1.5f, 3f, name + ".Lacunarity");
        layer.Gain = TerrainSettings.ClampLogged(layer.Gain, 0.2f, 0.8f, name + ".Gain");
        layer.WeightedStrength = TerrainSettings.ClampLogged(layer.WeightedStrength, 0f, 1f, name + ".WeightedStrength");

        return layer;
    }
}

[Serializable]
public class DomainWarpSettings
{
    // How far, in blocks, sample positions are pushed around
    public float Amplitude = 40f;
    public float Frequency = 0.003f;
    public int Octaves = 3;
    public float Lacunarity = 2f;
    public float Gain = 0.5f;

    public void Validate()
    {
        Amplitude = TerrainSettings.ClampLogged(Amplitude, 0f, 200f, "Warp.Amplitude");
        Frequency = TerrainSettings.ClampLogged(Frequency, 0.0001f, 0.1f, "Warp.Frequency");
        Octaves = TerrainSettings.ClampLogged(Octaves, 1, 6, "Warp.Octaves");
        Lacunarity = TerrainSettings.ClampLogged(Lacunarity, 1.5f, 3f, "Warp.Lacunarity");
        Gain = TerrainSettings.ClampLogged(Gain, 0.2f, 0.8f, "Warp.Gain");
    }
}

[Serializable]
public struct CurvePoint
{
    public float Input;
    public float Output;

    public CurvePoint(float input, float output)
    {
        Input = input;
        Output = output;
    }

    // Needs two or more points, sorted by input, with outputs in range
    public static CurvePoint[] ValidateCurve(CurvePoint[] curve, float minOutput, float maxOutput, string name)
    {
        if (curve == null || curve.Length < 2)
        {
            Debug.LogWarning("TerrainSettings: " + name + " needs at least two points, using a straight line");
            return new CurvePoint[] { new CurvePoint(-1f, minOutput), new CurvePoint(1f, maxOutput) };
        }

        CurvePoint[] sorted = (CurvePoint[])curve.Clone();
        Array.Sort(sorted, (a, b) => a.Input.CompareTo(b.Input));

        for (int i = 0; i < sorted.Length; i++)
        {
            sorted[i].Output = TerrainSettings.ClampLogged(sorted[i].Output, minOutput, maxOutput, name + "[" + i + "].Output");
        }

        return sorted;
    }
}

// Surface blocks chosen by terrain instead of biome. Blocks are named and resolved when chunks are set up
[Serializable]
public class SurfaceRuleSettings
{
    // Columns up to this many blocks above sea level become shore, including the sea floor
    public string ShoreBlock = "Sand";
    public int ShoreHeight = 1;
    public float ShoreJitter = 1.5f;

    // Columns at least this many blocks above a neighbour show bare rock
    public string CliffBlock = "Stone";
    public int CliffSlope = 3;

    // Snow line in blocks above sea level at temperature 0, moving by SnowLinePerTemperature per unit of temperature
    public string SnowBlock = "Snow";
    public float SnowLineHeight = 80f;
    public float SnowLinePerTemperature = 45f;
    public float SnowLineJitter = 6f;

    // Biome subsurface blocks between the surface and stone
    public int SubsurfaceDepthMin = 3;
    public int SubsurfaceDepthMax = 6;

    public void Validate(int seaLevel, int maxSurfaceHeight)
    {
        int landRange = maxSurfaceHeight - seaLevel;

        ShoreHeight = TerrainSettings.ClampLogged(ShoreHeight, 0, 16, "Surface.ShoreHeight");
        ShoreJitter = TerrainSettings.ClampLogged(ShoreJitter, 0f, 8f, "Surface.ShoreJitter");
        CliffSlope = TerrainSettings.ClampLogged(CliffSlope, 2, 64, "Surface.CliffSlope");
        SnowLineHeight = TerrainSettings.ClampLogged(SnowLineHeight, 0f, landRange, "Surface.SnowLineHeight");
        SnowLinePerTemperature = TerrainSettings.ClampLogged(SnowLinePerTemperature, 0f, landRange, "Surface.SnowLinePerTemperature");
        SnowLineJitter = TerrainSettings.ClampLogged(SnowLineJitter, 0f, 32f, "Surface.SnowLineJitter");
        SubsurfaceDepthMin = TerrainSettings.ClampLogged(SubsurfaceDepthMin, 1, 16, "Surface.SubsurfaceDepthMin");
        SubsurfaceDepthMax = TerrainSettings.ClampLogged(SubsurfaceDepthMax, SubsurfaceDepthMin, 16, "Surface.SubsurfaceDepthMax");
    }
}
