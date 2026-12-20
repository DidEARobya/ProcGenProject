using UnityEngine;

public readonly struct TerrainSample
{
    public readonly int Height;

    // Sea level climate, -1 to 1
    public readonly float Temperature;
    public readonly float Humidity;

    // Fine noise, roughly -1 to 1, for jittering surface details
    public readonly float SurfaceNoise;

    public TerrainSample(int height, float temperature, float humidity, float surfaceNoise)
    {
        Height = height;
        Temperature = temperature;
        Humidity = humidity;
        SurfaceNoise = surfaceNoise;
    }
}

// Height map terrain from layered noise. Sampling never writes state, so it's safe across threads
public class TerrainGenerator
{
    private const int _WarpSalt = 1;
    private const int _ContinentalnessSalt = 2;
    private const int _ErosionSalt = 3;
    private const int _PeaksSalt = 4;
    private const int _DetailSalt = 5;
    private const int _TemperatureSalt = 6;
    private const int _HumiditySalt = 7;
    private const int _SurfaceSalt = 8;

    private readonly TerrainSettings _Settings;

    private readonly FastNoiseLite _Warp;
    private readonly FastNoiseLite _Continentalness;
    private readonly FastNoiseLite _Erosion;
    private readonly FastNoiseLite _Peaks;
    private readonly FastNoiseLite _Detail;
    private readonly FastNoiseLite _Temperature;
    private readonly FastNoiseLite _Humidity;
    private readonly FastNoiseLite _Surface;

    private readonly ITerrainModifierSource _Modifiers;

    private readonly HeightCurve _ContinentalnessCurve;
    private readonly HeightCurve _ErosionCurve;
    private readonly HeightCurve _PeaksCurve;

    private readonly float _OceanShift;
    private readonly float _MountainScale;
    private readonly float _DetailScale;

    public int SeaLevel
    {
        get { return _Settings.SeaLevel; }
    }

    public SurfaceRuleSettings Surface
    {
        get { return _Settings.Surface; }
    }

    // Settings must already be validated. Modifiers are optional
    public TerrainGenerator(TerrainSettings settings, TerrainShapeOptions options, int seed, ITerrainModifierSource modifiers = null)
    {
        _Settings = settings;
        _Modifiers = modifiers;

        TerrainShapeOptions shape = options == null ? new TerrainShapeOptions() : options.Clone();
        shape.Clamp();

        float frequencyScale = 1f / shape.TerrainScale;

        _Warp = CreateWarp(settings.Warp, SeedUtility.Derive(seed, _WarpSalt), frequencyScale);
        _Continentalness = CreateNoise(settings.Continentalness, SeedUtility.Derive(seed, _ContinentalnessSalt), frequencyScale);
        _Erosion = CreateNoise(settings.Erosion, SeedUtility.Derive(seed, _ErosionSalt), frequencyScale);
        _Peaks = CreateNoise(settings.Peaks, SeedUtility.Derive(seed, _PeaksSalt), frequencyScale);
        _Detail = CreateNoise(settings.Detail, SeedUtility.Derive(seed, _DetailSalt), frequencyScale);
        _Temperature = CreateNoise(settings.Temperature, SeedUtility.Derive(seed, _TemperatureSalt), frequencyScale);
        _Humidity = CreateNoise(settings.Humidity, SeedUtility.Derive(seed, _HumiditySalt), frequencyScale);

        // Surface detail is block scale, so it ignores the terrain scale option
        _Surface = CreateNoise(settings.SurfaceNoise, SeedUtility.Derive(seed, _SurfaceSalt), 1f);

        _ContinentalnessCurve = new HeightCurve(settings.ContinentalnessCurve);
        _ErosionCurve = new HeightCurve(settings.ErosionCurve);
        _PeaksCurve = new HeightCurve(settings.PeaksCurve);

        _OceanShift = (0.5f - shape.OceanAmount) * 2f * settings.OceanShiftRange;
        _MountainScale = shape.MountainHeight;
        _DetailScale = shape.Roughness;
    }

    public TerrainSample Sample(int x, int z)
    {
        // Climate uses unwarped positions so biomes stay broad and smooth
        float temperature = Mathf.Clamp(_Temperature.GetNoise(x, z) * _Settings.TemperatureContrast, -1f, 1f);
        float humidity = Mathf.Clamp(_Humidity.GetNoise(x, z) * _Settings.HumidityContrast, -1f, 1f);
        float surfaceNoise = _Surface.GetNoise(x, z);

        TerrainModifiers modifiers = _Modifiers == null ? TerrainModifiers.Neutral : _Modifiers.GetModifiers(temperature, humidity);

        float warpedX = x;
        float warpedZ = z;

        if (_Warp != null)
        {
            _Warp.DomainWarp(ref warpedX, ref warpedZ);
        }

        float continentalness = _Continentalness.GetNoise(warpedX, warpedZ) + _OceanShift;
        float erosion = _Erosion.GetNoise(warpedX, warpedZ);
        float ridges = _Peaks.GetNoise(warpedX, warpedZ);
        float detail = _Detail.GetNoise(warpedX, warpedZ);

        float landMask = Mathf.InverseLerp(_Settings.MountainLandStart, _Settings.MountainLandFull, continentalness);
        float mountainStrength = _ErosionCurve.Evaluate(erosion) * landMask;

        float baseHeight = _ContinentalnessCurve.Evaluate(continentalness) + (modifiers.HeightOffset * landMask);
        float mountains = _PeaksCurve.Evaluate(ridges) * mountainStrength * _MountainScale * modifiers.MountainScale;
        float hills = detail * _Settings.DetailAmplitude * _DetailScale * modifiers.HillScale * Mathf.Lerp(_Settings.DetailFlatScale, 1f, mountainStrength);

        float height = ApplySoftCap(baseHeight + mountains + hills);
        int surface = Mathf.Clamp(Mathf.FloorToInt(height), _Settings.MinSurfaceHeight, _Settings.MaxSurfaceHeight);

        return new TerrainSample(surface, temperature, humidity, surfaceNoise);
    }

    // Eases heights above the cap start towards the max, so tall settings round off instead of flattening
    private float ApplySoftCap(float height)
    {
        float start = _Settings.SoftCapStart;

        if (height <= start)
        {
            return height;
        }

        float room = _Settings.MaxSurfaceHeight - start;

        return start + (room * (1f - Mathf.Exp(-(height - start) / room)));
    }

    private static FastNoiseLite CreateNoise(NoiseLayerSettings layer, int seed, float frequencyScale)
    {
        FastNoiseLite noise = new FastNoiseLite(seed);

        noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
        noise.SetFrequency(layer.Frequency * frequencyScale);
        noise.SetFractalType(GetFractalType(layer.FractalType));
        noise.SetFractalOctaves(layer.Octaves);
        noise.SetFractalLacunarity(layer.Lacunarity);
        noise.SetFractalGain(layer.Gain);
        noise.SetFractalWeightedStrength(layer.WeightedStrength);

        return noise;
    }

    private static FastNoiseLite CreateWarp(DomainWarpSettings warp, int seed, float frequencyScale)
    {
        if (warp.Amplitude <= 0f)
        {
            return null;
        }

        FastNoiseLite noise = new FastNoiseLite(seed);

        noise.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
        noise.SetDomainWarpAmp(warp.Amplitude);
        noise.SetFrequency(warp.Frequency * frequencyScale);
        noise.SetFractalType(FastNoiseLite.FractalType.DomainWarpProgressive);
        noise.SetFractalOctaves(warp.Octaves);
        noise.SetFractalLacunarity(warp.Lacunarity);
        noise.SetFractalGain(warp.Gain);

        return noise;
    }

    private static FastNoiseLite.FractalType GetFractalType(string fractalType)
    {
        switch (fractalType)
        {
            case NoiseLayerSettings.FractalRidged:
                return FastNoiseLite.FractalType.Ridged;
            case NoiseLayerSettings.FractalNone:
                return FastNoiseLite.FractalType.None;
        }

        return FastNoiseLite.FractalType.FBm;
    }
}
