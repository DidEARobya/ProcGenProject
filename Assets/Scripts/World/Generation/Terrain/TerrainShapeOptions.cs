using System;
using UnityEngine;

// Player facing multipliers on top of TerrainSettings, set from the world settings menu
[Serializable]
public class TerrainShapeOptions
{
    public const float MinTerrainScale = 0.5f;
    public const float MaxTerrainScale = 2f;
    public const float DefaultTerrainScale = 1f;

    public const float MinMountainHeight = 0.25f;
    public const float MaxMountainHeight = 2f;
    public const float DefaultMountainHeight = 1f;

    public const float MinRoughness = 0f;
    public const float MaxRoughness = 2f;
    public const float DefaultRoughness = 1f;

    public const float MinOceanAmount = 0.1f;
    public const float MaxOceanAmount = 0.9f;
    public const float DefaultOceanAmount = 0.5f;

    // Above 1 makes every feature wider
    public float TerrainScale = DefaultTerrainScale;
    public float MountainHeight = DefaultMountainHeight;
    public float Roughness = DefaultRoughness;

    // 0 is mostly land, 1 is mostly ocean
    public float OceanAmount = DefaultOceanAmount;

    public void Clamp()
    {
        TerrainScale = Mathf.Clamp(TerrainScale, MinTerrainScale, MaxTerrainScale);
        MountainHeight = Mathf.Clamp(MountainHeight, MinMountainHeight, MaxMountainHeight);
        Roughness = Mathf.Clamp(Roughness, MinRoughness, MaxRoughness);
        OceanAmount = Mathf.Clamp(OceanAmount, MinOceanAmount, MaxOceanAmount);
    }

    public TerrainShapeOptions Clone()
    {
        return (TerrainShapeOptions)MemberwiseClone();
    }
}
