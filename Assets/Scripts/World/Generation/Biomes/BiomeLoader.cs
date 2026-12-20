using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Reads every biome file in StreamingAssets/Biomes, in file name order
public static class BiomeLoader
{
    public const string DefaultRelativeFolder = "Biomes";

    public static BiomeDefinition[] Load(int worldHeight, Func<string, int> resolveBlock, string relativeFolder = DefaultRelativeFolder)
    {
        string folder = Path.Combine(Application.streamingAssetsPath, relativeFolder);
        List<BiomeDefinition> biomes = new List<BiomeDefinition>();

        if (Directory.Exists(folder) == false)
        {
            Debug.LogError("BiomeLoader: " + folder + " not found, using one fallback biome");
            return CreateFallback(worldHeight, resolveBlock);
        }

        string[] files = Directory.GetFiles(folder, "*.json");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        foreach (string file in files)
        {
            BiomeDefinition biome = ReadBiome(file);

            if (biome == null)
            {
                continue;
            }

            biome.Validate(worldHeight, resolveBlock);
            biomes.Add(biome);
        }

        if (biomes.Count == 0)
        {
            Debug.LogError("BiomeLoader: no biomes could be read from " + folder + ", using one fallback biome");
            return CreateFallback(worldHeight, resolveBlock);
        }

        Debug.Log("BiomeLoader: loaded " + biomes.Count + " biomes");
        return biomes.ToArray();
    }

    private static BiomeDefinition ReadBiome(string file)
    {
        try
        {
            BiomeDefinition biome = new BiomeDefinition();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(file), biome);

            if (string.IsNullOrWhiteSpace(biome.Name) == true)
            {
                biome.Name = Path.GetFileNameWithoutExtension(file);
            }

            return biome;
        }
        catch (Exception exception)
        {
            Debug.LogError("BiomeLoader: could not read " + file + ", skipping it. " + exception.Message);
            return null;
        }
    }

    private static BiomeDefinition[] CreateFallback(int worldHeight, Func<string, int> resolveBlock)
    {
        BiomeDefinition biome = new BiomeDefinition();
        biome.Name = "Fallback";
        biome.Validate(worldHeight, resolveBlock);

        return new BiomeDefinition[] { biome };
    }
}
