using System;
using UnityEngine;

// The blocks at the top of one column, after surface rules
public readonly struct SurfaceLayer
{
    public readonly int SurfaceBlock;
    public readonly int SubsurfaceBlock;
    public readonly int SubsurfaceDepth;

    // False when a rule replaced the biome's surface, so plants stay off sand, rock and snow
    public readonly bool AllowsVegetation;

    public SurfaceLayer(int surfaceBlock, int subsurfaceBlock, int subsurfaceDepth, bool allowsVegetation)
    {
        SurfaceBlock = surfaceBlock;
        SubsurfaceBlock = subsurfaceBlock;
        SubsurfaceDepth = subsurfaceDepth;
        AllowsVegetation = allowsVegetation;
    }
}

// Chooses surface blocks from height, slope and temperature, overriding the biome where they apply. Read only, so safe across threads
public class SurfaceRules
{
    private readonly SurfaceRuleSettings _Settings;
    private readonly int _SeaLevel;

    // -1 when the block name is unknown, which turns that rule off
    private readonly int _ShoreBlock;
    private readonly int _CliffBlock;
    private readonly int _SnowBlock;

    public SurfaceRules(SurfaceRuleSettings settings, int seaLevel, Func<string, int> resolveBlock)
    {
        _Settings = settings;
        _SeaLevel = seaLevel;

        _ShoreBlock = Resolve(settings.ShoreBlock, resolveBlock, "ShoreBlock");
        _CliffBlock = Resolve(settings.CliffBlock, resolveBlock, "CliffBlock");
        _SnowBlock = Resolve(settings.SnowBlock, resolveBlock, "SnowBlock");
    }

    // Shore wins over cliffs, and cliffs over snow, so peaks keep bare rock faces
    public SurfaceLayer Apply(int height, int slope, float temperature, float surfaceNoise, int biomeSurface, int biomeSubsurface)
    {
        float depthBlend = Mathf.Clamp01((surfaceNoise + 1f) * 0.5f);
        int depth = Mathf.RoundToInt(Mathf.Lerp(_Settings.SubsurfaceDepthMin, _Settings.SubsurfaceDepthMax, depthBlend));
        float aboveSea = height - _SeaLevel;

        if (_ShoreBlock >= 0 && aboveSea <= _Settings.ShoreHeight + (surfaceNoise * _Settings.ShoreJitter))
        {
            return new SurfaceLayer(_ShoreBlock, _ShoreBlock, depth, false);
        }

        if (_CliffBlock >= 0 && slope >= _Settings.CliffSlope)
        {
            return new SurfaceLayer(_CliffBlock, _CliffBlock, depth, false);
        }

        float snowLine = _Settings.SnowLineHeight + (temperature * _Settings.SnowLinePerTemperature) + (surfaceNoise * _Settings.SnowLineJitter);

        if (_SnowBlock >= 0 && aboveSea >= snowLine)
        {
            return new SurfaceLayer(_SnowBlock, biomeSubsurface, depth, false);
        }

        return new SurfaceLayer(biomeSurface, biomeSubsurface, depth, true);
    }

    private static int Resolve(string blockName, Func<string, int> resolveBlock, string field)
    {
        int id = resolveBlock(blockName);

        if (id < 0)
        {
            Debug.LogError("SurfaceRules: Surface." + field + " names unknown block '" + blockName + "', that rule is off");
        }

        return id;
    }
}
