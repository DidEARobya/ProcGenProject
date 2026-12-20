using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Serialization;

public class WorldManager : MonoBehaviour
{
    public static WorldManager Instance;
    private WorldSettings _WorldSettings;
    public WorldData WorldData;

    [FormerlySerializedAs("items")]
    public List<Item> Items = new List<Item>();

    [FormerlySerializedAs("player")]
    public PlayerController Player;
    [FormerlySerializedAs("spawnPosition")]
    public Vector3Int SpawnPosition;

    [FormerlySerializedAs("gravity")]
    public float Gravity = -13f;

    [FormerlySerializedAs("blockData")]
    [SerializeField]
    public BlockData[] BlockData;

    [FormerlySerializedAs("blockMaterial")]
    [SerializeField]
    public Material BlockMaterial;
    [FormerlySerializedAs("transparentBlockMaterial")]
    [SerializeField]
    public Material TransparentBlockMaterial;
    [FormerlySerializedAs("waterMaterial")]
    [SerializeField]
    public Material WaterMaterial;

    private void Awake()
    {
        if (Instance != null)
        {
            return;
        }

        Instance = this;

        _WorldSettings = WorldSettings.Instance;

        if (_WorldSettings == null)
        {
            Debug.LogWarning("WorldManager: no WorldSettings found, using default world options");
            WorldData = WorldSettings.CreateWorldData(new WorldOptions());
        }
        else
        {
            WorldData = _WorldSettings.CreateWorldData();
        }
    }

    private void Update()
    {
        if (Items.Count == 0)
        {
            return;
        }

        for (int i = 0; i < Items.Count; i++)
        {
            Items[i].TickLifeSpan(Time.deltaTime);
        }
    }
    // Position is the empty block the player's feet occupy
    public void SpawnPlayer(Vector3Int position)
    {
        Player.PlaceAt(position);
    }

    public float GenerateSeedValue()
    {
        System.Random rand = new System.Random(WorldData.Seed);
        // Fractional so noise samples never line up with the Perlin lattice
        float val = (float)((rand.NextDouble() * 20000.0) - 10000.0);

        return val;
    }
}

public class WorldData
{
    public bool EnableThreading;

    public int Seed;
    public TerrainShapeOptions TerrainOptions;

    public int ChunkWidth;
    public int ChunkHeight;

    public int WorldSizeInChunks = 2000;
    public int WorldSizeInVoxels
    {
        get { return WorldSizeInChunks * ChunkWidth; }
    }

    public int LoadDistance;
    public int ViewDistanceInChunks;

    public WorldData(bool enableThreading, int seed, TerrainShapeOptions terrainOptions, int loadDistance, int viewDistance)
    {
        EnableThreading = enableThreading;

        Seed = seed;
        TerrainOptions = terrainOptions;

        ChunkWidth = 16;
        ChunkHeight = 256;

        LoadDistance = loadDistance;
        ViewDistanceInChunks = viewDistance;
    }
}
