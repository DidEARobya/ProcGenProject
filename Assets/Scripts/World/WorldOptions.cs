using System;
using UnityEngine;

// Everything the world settings menu can change, with the ranges it may be set to
[Serializable]
public class WorldOptions
{
    public const int MinViewDistance = 2;
    public const int MaxViewDistance = 10;
    public const int DefaultViewDistance = 5;

    // Chunks past the view are generated ahead of time, so load must stay above view
    public const int LoadDistanceMargin = 1;
    public const int MaxLoadDistance = 12;
    public const int DefaultLoadDistance = 8;

    public const int DefaultSeed = 32;

    public int Seed = DefaultSeed;
    public bool EnableThreading = false;
    public int ViewDistance = DefaultViewDistance;
    public int LoadDistance = DefaultLoadDistance;
    public TerrainShapeOptions Terrain = new TerrainShapeOptions();

    public int MinLoadDistance
    {
        get { return ViewDistance + LoadDistanceMargin; }
    }

    public void Clamp()
    {
        ViewDistance = Mathf.Clamp(ViewDistance, MinViewDistance, MaxViewDistance);
        LoadDistance = Mathf.Clamp(LoadDistance, MinLoadDistance, MaxLoadDistance);

        if (Terrain == null)
        {
            Terrain = new TerrainShapeOptions();
        }

        Terrain.Clamp();
    }

    public void ResetToDefaults()
    {
        EnableThreading = false;
        ViewDistance = DefaultViewDistance;
        LoadDistance = DefaultLoadDistance;
        Terrain = new TerrainShapeOptions();
    }
}
