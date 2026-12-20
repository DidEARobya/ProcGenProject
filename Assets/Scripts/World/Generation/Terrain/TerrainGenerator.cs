using UnityEngine;

public readonly struct TerrainSample
{
    public readonly int Height;

    // -1 cold to 1 hot
    public readonly float Temperature;

    // -1 deep water, 0 sea level, 1 high ground
    public readonly float Elevation;

    public TerrainSample(int height, float temperature, float elevation)
    {
        Height = height;
        Temperature = temperature;
        Elevation = elevation;
    }
}

// Height map terrain from layered noise. Sampling never writes state, so it's safe across threads
public class TerrainGenerator
{
    private const int WarpSalt = 1;
    private const int ContinentalnessSalt = 2;
    private const int ErosionSalt = 3;
    private const int PeaksSalt = 4;
    private const int DetailSalt = 5;
    private const int TemperatureSalt = 6;

    private readonly TerrainSettings _Settings;

    private readonly FastNoiseLite _Warp;
    private readonly FastNoiseLite _Continentalness;
    private readonly FastNoiseLite _Erosion;
    private readonly FastNoiseLite _Peaks;
    private readonly FastNoiseLite _Detail;
    private readonly FastNoiseLite _Temperature;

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

    public int SubsurfaceDepth
    {
        get { return _Settings.SubsurfaceDepth; }
    }

    // Settings must already be validated
    public TerrainGenerator(TerrainSettings settings, TerrainShapeOptions options, int seed)
    {
        _Settings = settings;

        TerrainShapeOptions shape = options == null ? new TerrainShapeOptions() : options.Clone();
        shape.Clamp();

        float frequencyScale = 1f / shape.TerrainScale;

        _Warp = CreateWarp(settings.Warp, SeedUtility.Derive(seed, WarpSalt), frequencyScale);
        _Continentalness = CreateNoise(settings.Continentalness, SeedUtility.Derive(seed, ContinentalnessSalt), frequencyScale);
        _Erosion = CreateNoise(settings.Erosion, SeedUtility.Derive(seed, ErosionSalt), frequencyScale);
        _Peaks = CreateNoise(settings.Peaks, SeedUtility.Derive(seed, PeaksSalt), frequencyScale);
        _Detail = CreateNoise(settings.Detail, SeedUtility.Derive(seed, DetailSalt), frequencyScale);
        _Temperature = CreateNoise(settings.Temperature, SeedUtility.Derive(seed, TemperatureSalt), frequencyScale);

        _ContinentalnessCurve = new HeightCurve(settings.ContinentalnessCurve);
        _ErosionCurve = new HeightCurve(settings.ErosionCurve);
        _PeaksCurve = new HeightCurve(settings.PeaksCurve);

        _OceanShift = (0.5f - shape.OceanAmount) * 2f * settings.OceanShiftRange;
        _MountainScale = shape.MountainHeight;
        _DetailScale = shape.Roughness;
    }

    public TerrainSample Sample(int x, int z)
    {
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

        float baseHeight = _ContinentalnessCurve.Evaluate(continentalness);
        float mountains = _PeaksCurve.Evaluate(ridges) * mountainStrength * _MountainScale;
        float hills = detail * _Settings.DetailAmplitude * _DetailScale * Mathf.Lerp(_Settings.DetailFlatScale, 1f, mountainStrength);

        float height = ApplySoftCap(baseHeight + mountains + hills);
        int surface = Mathf.Clamp(Mathf.FloorToInt(height), _Settings.MinSurfaceHeight, _Settings.MaxSurfaceHeight);

        float temperature = Mathf.Clamp(_Temperature.GetNoise(x, z) * _Settings.TemperatureContrast, -1f, 1f);
        float elevation = Mathf.Clamp((surface - _Settings.SeaLevel) / _Settings.BiomeElevationRange, -1f, 1f);

        return new TerrainSample(surface, temperature, elevation);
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
