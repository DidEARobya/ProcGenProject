using System;
using System.IO;
using UnityEngine;

public static class TerrainSettingsLoader
{
    public const string DefaultRelativePath = "Terrain/TerrainSettings.json";

    // Values missing from the file keep their code defaults, a missing or broken file uses defaults only
    public static TerrainSettings Load(int worldHeight, string relativePath = DefaultRelativePath)
    {
        TerrainSettings settings = new TerrainSettings();
        string path = Path.Combine(Application.streamingAssetsPath, relativePath);

        if (File.Exists(path) == false)
        {
            Debug.LogWarning("TerrainSettingsLoader: " + path + " not found, using default terrain settings");
            settings.Validate(worldHeight);
            return settings;
        }

        try
        {
            JsonUtility.FromJsonOverwrite(File.ReadAllText(path), settings);
        }
        catch (Exception exception)
        {
            Debug.LogError("TerrainSettingsLoader: could not read " + path + ", using default terrain settings. " + exception.Message);
            settings = new TerrainSettings();
        }

        settings.Validate(worldHeight);
        return settings;
    }
}
