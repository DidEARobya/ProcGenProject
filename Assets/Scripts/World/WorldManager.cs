using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public class WorldManager : MonoBehaviour
{
    public static WorldManager instance;
    private WorldSettings worldSettings;
    public WorldData worldData;

    public List<Item> items = new List<Item>();

    public PlayerController player;
    public Vector3Int spawnPosition;

    public float gravity = -13f;

    [SerializeField]
    public BlockData[] blockData;

    [SerializeField]
    public Material blockMaterial;
    [SerializeField]
    public Material transparentBlockMaterial;
    [SerializeField]
    public Material waterMaterial;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;

            worldSettings = WorldSettings.instance;

            if (worldSettings == null)
            {
                Debug.LogWarning("WorldManager: no WorldSettings found, using default world options");
                worldData = WorldSettings.CreateWorldData(new WorldOptions());
            }
            else
            {
                worldData = worldSettings.CreateWorldData();
            }
        }
    }

    private void Update()
    {
        if(items.Count > 0)
        {
            for (int i = 0; i < items.Count; i++)
            {
                items[i].TickLifeSpan(Time.deltaTime);
            }
        }
    }
    // Position is the empty block the player's feet occupy
    public void SpawnPlayer(Vector3Int position)
    {
        player.PlaceAt(position);
    }

    public float GenerateSeedValue()
    {
        System.Random rand = new System.Random(worldData.seed);
        // Fractional so noise samples never line up with the Perlin lattice
        float val = (float)((rand.NextDouble() * 20000.0) - 10000.0);

        return val;
    }
}

public class WorldData
{
    public bool enableThreading;

    public int seed;
    public TerrainShapeOptions terrainOptions;

    public int chunkWidth;
    public int chunkHeight;

    public int worldSizeInChunks = 2000;
    public int worldSizeInVoxels
    {
        get { return worldSizeInChunks * chunkWidth; }
    }

    public int loadDistance;
    public int viewDistanceInChunks;

    public WorldData(bool _enableThreading, int _seed, TerrainShapeOptions _terrainOptions, int _loadDistance, int _viewDistance)
    {
        enableThreading = _enableThreading;

        seed = _seed;
        terrainOptions = _terrainOptions;

        chunkWidth = 16;
        chunkHeight = 256;

        loadDistance = _loadDistance;
        viewDistanceInChunks = _viewDistance;
    }
}
