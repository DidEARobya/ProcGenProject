using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using UnityEngine;
using UnityEngine.XR;


public class ChunkLoader : MonoBehaviour, ITerrainSurface, ILoadingProgress
{
    public static ChunkLoader instance;

    Transform player;

    // Biomes from StreamingAssets/Biomes, and the shared rules that override their surface
    private BiomeMap _BiomeMap;
    private SurfaceRules _SurfaceRules;

    WorldManager worldManager;
    WorldData worldData;

    // Seeded offset for the vegetation and lode noise
    float offset;

    private TerrainGenerator _Terrain;

    protected float[,] noiseMap;

    protected int chunkCount;
    protected int voxelCount;

    protected int chunkWidth;
    protected int chunkHeight;

    protected int loadDistance;
    protected int viewDistance;

    ChunkData[,] chunkData;
    Chunk[,] chunks;

    List<ChunkVector> activeChunks = new List<ChunkVector>();
    List<ChunkVector> loadedChunks = new List<ChunkVector>();

    public ChunkVector currentChunk;
    ChunkVector lastChunk;

    public Queue<Chunk> toDraw = new Queue<Chunk>();
    public List<Chunk> toUpdate = new List<Chunk>();
    public List<Chunk> toLoad = new List<Chunk>();

    Queue<Queue<VoxelMod>> modifications = new Queue<Queue<VoxelMod>>();
    private bool applyingMods = false;

    // Structure blocks waiting for their chunk's next build, kept until that chunk exists
    private readonly Dictionary<Vector2Int, List<VoxelMod>> _PendingMods = new Dictionary<Vector2Int, List<VoxelMod>>();

    // Structures queued but not yet handed to their chunks
    private int _ModBatchesInFlight;

    Thread chunkUpdateThread;
    public object updateThreadLock = new object();

    Thread chunkLoadThread;
    public object loadThreadLock = new object();

    [SerializeField]
    private int _SpawnSearchRadius = 64;

    // How far to look for land when the centre is out at sea
    [SerializeField]
    private int _LandSearchRadius = 4096;

    // Chunks the player can see at spawn, loading ends once all are drawn
    private readonly List<Chunk> _SpawnChunks = new List<Chunk>();

    public float LoadProgress { get; private set; }
    public bool IsLoaded { get; private set; }

    public event System.Action<float> LoadProgressChanged;
    public event System.Action LoadingComplete;

    // Set in Awake so it's ready before any other script's Start
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
    }

    private void Start()
    {
        if(instance == this)
        {
            worldManager = WorldManager.instance;
            worldData = worldManager.worldData;
            player = worldManager.player.transform;

            offset = WorldManager.instance.GenerateSeedValue();

            chunkCount = worldData.worldSizeInChunks;
            voxelCount = worldData.worldSizeInVoxels;

            chunkWidth = worldData.chunkWidth;
            chunkHeight = worldData.chunkHeight;

            TerrainSettings terrainSettings = TerrainSettingsLoader.Load(chunkHeight);
            BiomeDefinition[] biomes = BiomeLoader.Load(chunkHeight, FindBlockId);
            _BiomeMap = new BiomeMap(biomes, terrainSettings.BiomeBlendWidth, terrainSettings.BiomeBorderJitter);
            _SurfaceRules = new SurfaceRules(terrainSettings.Surface, terrainSettings.SeaLevel, FindBlockId);
            _Terrain = new TerrainGenerator(terrainSettings, worldData.terrainOptions, worldData.seed, _BiomeMap);

            loadDistance = worldData.loadDistance;
            viewDistance = worldData.viewDistanceInChunks;

            chunkData = new ChunkData[chunkCount, chunkCount];
            chunks = new Chunk[chunkCount, chunkCount];

            if (worldData.enableThreading == true)
            {
                chunkUpdateThread = new Thread(new ThreadStart(ThreadedUpdate));
                chunkUpdateThread.Start();

                chunkLoadThread = new Thread(new ThreadStart(ThreadedLoad));
                chunkLoadThread.Start();
            }

            Vector2Int worldCentre = new Vector2Int(voxelCount / 2, voxelCount / 2);
            Vector3Int spawn = SpawnFinder.FindSpawn(this, worldCentre, _SpawnSearchRadius, _LandSearchRadius);

            Debug.Log("ChunkLoader: spawning at " + (spawn.x - worldCentre.x) + ", " + spawn.y + ", " + (spawn.z - worldCentre.y));

            worldManager.spawnPosition = spawn;
            worldManager.SpawnPlayer(spawn);

            GenerateSpawnChunks(spawn);
        }
    }

    private void Update()
    {
        currentChunk = GetChunkVectorFromVector3(player.position);

        if (currentChunk.Equals(lastChunk) == false)
        {
            CheckLoadDistance();
            CheckViewDistance();
            lastChunk = currentChunk;
        }

        DrawNextChunk();
        UpdateLoadingProgress();

        if (worldData.enableThreading == false)
        {
            if (toLoad.Count > 0)
            {
                LoadChunk();
            }

            if (applyingMods == false)
            {
                ApplyModifications();
            }

            if (toUpdate.Count > 0)
            {
                UpdateChunks();
            }
        }
    }

    private void DrawNextChunk()
    {
        Chunk chunk;

        lock (toDraw)
        {
            if (toDraw.Count == 0)
            {
                return;
            }

            chunk = toDraw.Dequeue();
        }

        chunk.CreateMesh();
    }

    private void UpdateLoadingProgress()
    {
        if (IsLoaded == true || _SpawnChunks.Count == 0)
        {
            return;
        }

        int stagesDone = 0;
        int stagesTotal = _SpawnChunks.Count * Chunk.LoadStageCount;

        foreach (Chunk chunk in _SpawnChunks)
        {
            stagesDone += chunk.LoadStage;
        }

        // A tree rebuild can briefly undo a stage, so never report going backwards
        float progress = Mathf.Max((float)stagesDone / stagesTotal, LoadProgress);

        if (progress != LoadProgress)
        {
            LoadProgress = progress;
            LoadProgressChanged?.Invoke(progress);
        }

        if (stagesDone < stagesTotal || Volatile.Read(ref _ModBatchesInFlight) > 0)
        {
            return;
        }

        IsLoaded = true;
        _SpawnChunks.Clear();

        Debug.Log("ChunkLoader: spawn area loaded");
        LoadingComplete?.Invoke();
    }

    protected void GenerateSpawnChunks(Vector3Int spawn)
    {
        ChunkVector spawnChunk = GetChunkVectorFromVector3(spawn);

        // Same area CheckViewDistance makes visible
        for(int x = spawnChunk.x - viewDistance; x < spawnChunk.x + viewDistance; x++)
        {
            for (int z = spawnChunk.z - viewDistance; z < spawnChunk.z + viewDistance; z++)
            {
                if (IsChunkInWorld(new ChunkVector(x, z)) == false)
                {
                    continue;
                }

                CreateChunk(x, z);
                _SpawnChunks.Add(chunks[x, z]);
            }
        }

        lastChunk = currentChunk;
    }
    private void CreateChunk(int x, int z)
    {
        ChunkVector vector = new ChunkVector(x, z);

        if(chunkData[x, z] == null)
        {
            chunkData[x, z] = new ChunkData(vector, chunkWidth, chunkHeight);
        }

        chunks[x, z] = new Chunk(chunkData[x, z]);
    }
    private void UpdateChunks()
    {
        Chunk chunk;

        lock (updateThreadLock)
        {
            if (toUpdate.Count == 0)
            {
                return;
            }

            chunk = toUpdate[0];
            toUpdate.RemoveAt(0);
        }

        if (chunk == null)
        {
            return;
        }

        // Built outside the lock so edits made during the build are queued again, not lost
        chunk.UpdateChunk();
    }

    void ThreadedUpdate()
    {
        while(true)
        {
            ApplyModifications();

            if (toUpdate.Count == 0)
            {
                Thread.Sleep(1);
                continue;
            }

            UpdateChunks();
        }
    }
    void ThreadedLoad()
    {
        while (true)
        {
            if (toLoad.Count == 0)
            {
                Thread.Sleep(1);
                continue;
            }

            LoadChunk();
        }
    }
    private void OnApplicationQuit()
    {
        if (worldData.enableThreading == true)
        {
            chunkUpdateThread.Abort();
            chunkLoadThread.Abort();
        }
    }
    private void OnDisable()
    {
        if (worldData.enableThreading == true)
        {
            chunkUpdateThread.Abort();
            chunkLoadThread.Abort();
        }
    }
    private void LoadChunk()
    {
        Chunk chunk;

        lock (loadThreadLock)
        {
            if (toLoad.Count == 0)
            {
                return;
            }

            chunk = toLoad[0];
            toLoad.RemoveAt(0);
        }

        if (chunk == null || chunk.LoadChunk() == true)
        {
            return;
        }

        lock (loadThreadLock)
        {
            toLoad.Add(chunk);
        }
    }
    private void ApplyModifications()
    {
        HashSet<Vector2Int> touchedChunks = new HashSet<Vector2Int>();

        while (true)
        {
            Queue<VoxelMod> queue;

            lock (modifications)
            {
                if (modifications.Count == 0)
                {
                    return;
                }

                queue = modifications.Dequeue();
            }

            touchedChunks.Clear();

            lock (_PendingMods)
            {
                while (queue.Count > 0)
                {
                    VoxelMod mod = queue.Dequeue();

                    Vector2Int key = new Vector2Int(Mathf.FloorToInt(mod.position.x / (float)chunkWidth), Mathf.FloorToInt(mod.position.z / (float)chunkWidth));

                    if (IsChunkInWorld(new ChunkVector(key.x, key.y)) == false)
                    {
                        continue;
                    }

                    if (_PendingMods.TryGetValue(key, out List<VoxelMod> pending) == false)
                    {
                        pending = new List<VoxelMod>();
                        _PendingMods.Add(key, pending);
                    }

                    pending.Add(mod);
                    touchedChunks.Add(key);
                }
            }

            foreach (Vector2Int key in touchedChunks)
            {
                // Read once, the main thread can unload the chunk at any point
                Chunk chunk = chunks[key.x, key.y];

                // A chunk that doesn't exist yet takes its blocks when it's first built
                if (chunk != null)
                {
                    chunk.QueueRebuild();
                }
            }

            Interlocked.Decrement(ref _ModBatchesInFlight);
        }
    }

    // Hands a chunk the structure blocks that landed in it, or null if there are none
    public List<VoxelMod> TakeModifications(ChunkVector chunk)
    {
        Vector2Int key = new Vector2Int(chunk.x, chunk.z);

        lock (_PendingMods)
        {
            if (_PendingMods.TryGetValue(key, out List<VoxelMod> pending) == false)
            {
                return null;
            }

            _PendingMods.Remove(key);
            return pending;
        }
    }

    protected ChunkVector GetChunkVectorFromVector3(Vector3 pos)
    {
        int x = Mathf.FloorToInt(pos.x / chunkWidth);
        int z = Mathf.FloorToInt(pos.z / chunkWidth);

        if (x < 0 || x > worldData.worldSizeInChunks || z < 0 || z > worldData.worldSizeInChunks)
        {
            return null;
        }

        return new ChunkVector(x, z);
    }
    public Chunk GetChunkFromVector3(Vector3 pos)
    {
        int x = Mathf.FloorToInt(pos.x / chunkWidth);
        int z = Mathf.FloorToInt(pos.z / chunkWidth);

        if(x < 0 || x > worldData.worldSizeInChunks - 1 || z < 0 || z > worldData.worldSizeInChunks - 1)
        {
            return null;
        }

        return chunks[x, z];
    }
    protected void CheckLoadDistance()
    {
        ChunkVector chunkVector = GetChunkVectorFromVector3(player.position);
        lastChunk = currentChunk;

        List<ChunkVector> lastLoaded = new List<ChunkVector>(loadedChunks);
        loadedChunks.Clear();

        List<ChunkVector> toCreate = new List<ChunkVector>();

        for (int x = chunkVector.x - loadDistance; x < chunkVector.x + loadDistance; x++)
        {
            for (int z = chunkVector.z - loadDistance; z < chunkVector.z + loadDistance; z++)
            {
                ChunkVector temp = new ChunkVector(x, z);

                if (IsChunkInWorld(temp))
                {
                    if (chunks[x, z] == null)
                    {
                        toCreate.Add(temp);
                    }

                    loadedChunks.Add(temp);

                    for (int i = 0; i < lastLoaded.Count; i++)
                    {
                        if (lastLoaded[i].Equals(temp))
                        {
                            lastLoaded.RemoveAt(i);
                            break;
                        }
                    }
                }
            }
        }

        // Nearest first, so the ring around the view is generated before far chunks
        toCreate.Sort((a, b) => GetChunkDistanceSquared(a, chunkVector).CompareTo(GetChunkDistanceSquared(b, chunkVector)));

        foreach (ChunkVector vector in toCreate)
        {
            CreateChunk(vector.x, vector.z);
        }

        for (int i = 0; i < lastLoaded.Count; i++)
        {
            chunkData[lastLoaded[i].x, lastLoaded[i].z] = chunks[lastLoaded[i].x, lastLoaded[i].z].SaveChunk();
            chunks[lastLoaded[i].x, lastLoaded[i].z] = null;
            loadedChunks.Remove(lastLoaded[i]);
        }
    }
    private static int GetChunkDistanceSquared(ChunkVector a, ChunkVector b)
    {
        int x = a.x - b.x;
        int z = a.z - b.z;

        return (x * x) + (z * z);
    }

    protected void CheckViewDistance()
    {
        ChunkVector chunkVector = GetChunkVectorFromVector3(player.position);
        lastChunk = currentChunk;

        List<ChunkVector> lastActive = new List<ChunkVector>(activeChunks);
        activeChunks.Clear();

        for(int x = chunkVector.x - viewDistance; x < chunkVector.x + viewDistance; x++)
        {
            for (int z = chunkVector.z - viewDistance; z < chunkVector.z + viewDistance; z++)
            {
                ChunkVector temp = new ChunkVector(x, z);

                if (IsChunkInWorld(temp))
                {
                    if (chunks[x, z] != null)
                    {
                        if (chunks[x, z].isActive == false)
                        {
                            chunks[x, z].isActive = true; 
                        }

                        activeChunks.Add(temp);
                    }
                }

                for(int i = 0; i < lastActive.Count; i++)
                {
                    if (lastActive[i].Equals(temp))
                    {
                        lastActive.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        for (int i = 0; i < lastActive.Count; i++)
        {
            if (chunks[lastActive[i].x, lastActive[i].z] != null)
            {
                chunks[lastActive[i].x, lastActive[i].z].isActive = false;
            }

            activeChunks.Remove(lastActive[i]);
        }
    }
    // Side-effect free, for lookups outside chunk generation
    public int GetVoxel(Vector3Int pos)
    {
        if (IsVoxelInWorld(pos) == false)
        {
            return 0;
        }

        Vector2Int column = new Vector2Int(pos.x, pos.z);
        TerrainSample sample = _Terrain.Sample(column.x, column.y);
        int slope = 0;

        // Slope only changes the surface layer, so skip its four extra samples elsewhere
        if (pos.y <= sample.Height && pos.y >= sample.Height - _Terrain.Surface.SubsurfaceDepthMax)
        {
            slope = GetSlope(column, sample.Height);
        }

        return GetVoxelValue(pos, BuildColumn(sample, slope), false);
    }

    // Chunk generation only: also queues any structure that grows from this voxel
    public int GenerateVoxel(Vector3Int pos, TerrainColumn column)
    {
        if (IsVoxelInWorld(pos) == false)
        {
            return 0;
        }

        return GetVoxelValue(pos, column, true);
    }

    public TerrainColumn GetColumn(Vector2Int column)
    {
        TerrainSample sample = _Terrain.Sample(column.x, column.y);

        return BuildColumn(sample, GetSlope(column, sample.Height));
    }

    private int GetSlope(Vector2Int column, int height)
    {
        return Mathf.Max(
            Mathf.Max(Mathf.Abs(height - GetSurfaceHeight(column + Vector2Int.right)), Mathf.Abs(height - GetSurfaceHeight(column + Vector2Int.left))),
            Mathf.Max(Mathf.Abs(height - GetSurfaceHeight(column + Vector2Int.up)), Mathf.Abs(height - GetSurfaceHeight(column + Vector2Int.down))));
    }

    // Fills a square of columns from origin, sampling a one block border so edge slopes match the neighbouring chunk
    public void FillColumns(Vector3Int origin, TerrainColumn[,] columns)
    {
        int width = columns.GetLength(0);
        TerrainSample[,] samples = new TerrainSample[width + 2, width + 2];

        for (int x = 0; x < width + 2; x++)
        {
            for (int z = 0; z < width + 2; z++)
            {
                samples[x, z] = _Terrain.Sample(origin.x + x - 1, origin.z + z - 1);
            }
        }

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < width; z++)
            {
                TerrainSample sample = samples[x + 1, z + 1];

                int slope = Mathf.Max(
                    Mathf.Max(Mathf.Abs(sample.Height - samples[x + 2, z + 1].Height), Mathf.Abs(sample.Height - samples[x, z + 1].Height)),
                    Mathf.Max(Mathf.Abs(sample.Height - samples[x + 1, z + 2].Height), Mathf.Abs(sample.Height - samples[x + 1, z].Height)));

                columns[x, z] = BuildColumn(sample, slope);
            }
        }
    }

    private TerrainColumn BuildColumn(TerrainSample sample, int slope)
    {
        BiomeDefinition biome = _BiomeMap.Select(sample.Temperature, sample.Humidity, sample.SurfaceNoise);
        SurfaceLayer surface = _SurfaceRules.Apply(sample.Height, slope, sample.Temperature, sample.SurfaceNoise, biome.SurfaceBlockId, biome.SubsurfaceBlockId);

        return new TerrainColumn(sample.Height, biome, surface);
    }

    private int GetVoxelValue(Vector3Int pos, TerrainColumn column, bool queueStructures)
    {
        int yPos = pos.y;
        int terrainHeight = column.Height;
        BiomeDefinition biome = column.Biome;
        SurfaceLayer surface = column.Surface;

        if (yPos > terrainHeight)
        {
            if (yPos > _Terrain.SeaLevel)
            {
                return 0;
            }

            return BlockIds.Water;
        }

        //Terrain Pass
        int voxelValue;
        bool isBelowSurfaceLayer = yPos < terrainHeight - surface.SubsurfaceDepth;

        if (isBelowSurfaceLayer == true)
        {
            voxelValue = BlockIds.Stone;
        }
        else if (yPos < terrainHeight)
        {
            voxelValue = surface.SubsurfaceBlock;
        }
        else
        {
            voxelValue = surface.SurfaceBlock;
        }

        //Lode Pass, below the surface layer only so cliffs and peaks keep their faces
        if (isBelowSurfaceLayer == true)
        {
            foreach (LodeDefinition lode in biome.Lodes)
            {
                if (lode.IsValid == false || yPos <= lode.MinHeight || yPos >= lode.MaxHeight)
                {
                    continue;
                }

                if (Perlin.Get3DPerlin(pos, lode.Offset + offset, lode.Scale, lode.Threshold) == true)
                {
                    voxelValue = lode.BlockId;
                }
            }
        }

        //Vegetation pass
        if (queueStructures == true && yPos == terrainHeight && HasVegetation(new Vector2Int(pos.x, pos.z), column) == true)
        {
            BiomeVegetation vegetation = biome.Vegetation;
            Queue<VoxelMod> structure = Structures.GenerateVegetation(vegetation.TypeIndex, pos, vegetation.MinSize, vegetation.MaxSize, worldData.seed);

            lock (modifications)
            {
                Interlocked.Increment(ref _ModBatchesInFlight);
                modifications.Enqueue(structure);
            }
        }

        return voxelValue;
    }

    private bool HasVegetation(Vector2Int column, TerrainColumn terrain)
    {
        BiomeVegetation vegetation = terrain.Biome.Vegetation;

        if (vegetation.Enabled == false || terrain.Surface.AllowsVegetation == false || terrain.Height < _Terrain.SeaLevel)
        {
            return false;
        }

        if (Perlin.GetVegetationZoneNoise(column, offset, vegetation.ZoneScale) <= vegetation.ZoneThreshold)
        {
            return false;
        }

        return Perlin.GetVegetationDensityNoise(column, offset, vegetation.DensityScale) > vegetation.DensityThreshold;
    }

    // Biome files name their blocks, matched against the block list without case
    private int FindBlockId(string blockName)
    {
        if (string.IsNullOrWhiteSpace(blockName) == true)
        {
            return -1;
        }

        BlockData[] blocks = worldManager.blockData;

        for (int i = 0; i < blocks.Length; i++)
        {
            if (string.Equals(blocks[i].blockName, blockName.Trim(), System.StringComparison.OrdinalIgnoreCase) == true)
            {
                return i;
            }
        }

        return -1;
    }

    // Side-effect free terrain queries, safe to call before any chunk exists
    public int GetSurfaceHeight(Vector2Int column)
    {
        return _Terrain.Sample(column.x, column.y).Height;
    }

    public bool IsUnderWater(Vector2Int column)
    {
        return GetSurfaceHeight(column) < _Terrain.SeaLevel;
    }

    public bool HasVegetation(Vector2Int column)
    {
        return HasVegetation(column, GetColumn(column));
    }

    public bool CheckForVoxel(Vector3 pos)
    {
        ChunkVector vector = new ChunkVector(Vector3Int.FloorToInt(pos));

        if(IsVoxelInWorld(Vector3Int.FloorToInt(pos)) == false)
        {
            return false;
        }

        if (chunks[vector.x, vector.z] != null && chunks[vector.x, vector.z].isEditable == true)
        {
            return worldManager.blockData[chunks[vector.x, vector.z].GetVoxelFromVector3(Vector3Int.FloorToInt(pos))].isSolid;
        }

        return worldManager.blockData[GetVoxel(Vector3Int.FloorToInt(pos))].isSolid;
    }
    public bool CheckForVisibleVoxel(Vector3Int pos)
    {
        ChunkVector vector = new ChunkVector(pos);

        if (IsVoxelInWorld(pos) == false)
        {
            return false;
        }

        Chunk chunk = chunks[vector.x, vector.z];

        if (chunk != null && chunk.isEditable == true)
        {
            return worldManager.blockData[chunk.GetVoxelFromVector3(pos)].hasVisibleNeighbors;
        }

        return worldManager.blockData[GetVoxel(pos)].hasVisibleNeighbors;
    }
    public bool CheckForWaterVoxel(Vector3Int pos)
    {
        ChunkVector vector = new ChunkVector(pos);

        if (IsVoxelInWorld(pos) == false)
        {
            return false;
        }

        Chunk chunk = chunks[vector.x, vector.z];

        if (chunk != null && chunk.isEditable == true)
        {
            return worldManager.blockData[chunk.GetVoxelFromVector3(pos)].isWater;
        }

        return worldManager.blockData[GetVoxel(pos)].isWater;
    }

    public int GetVoxelFromVector3Int(Vector3Int pos)
    {
        Chunk temp = GetChunkFromVector3(pos);

        if(temp == null)
        {
            return 0;
        }

        return temp.GetVoxelFromVector3(pos);
    }
    protected bool IsChunkInWorld(ChunkVector pos)
    {
        if (pos.x >= 0 && pos.x < chunkCount && pos.z >= 0 && pos.z < chunkCount)
        {
            return true;
        }

        return false;
    }
    protected bool IsVoxelInWorld(Vector3Int pos)
    {
        if (pos.x >= 0 && pos.x < voxelCount && pos.y >= 0 && pos.y < chunkHeight && pos.z >= 0 && pos.z < voxelCount)
        {
            return true;
        }

        return false;
    }
}

public class VoxelMod
{
    public Vector3Int position;
    public int id;

    public VoxelMod(Vector3Int _position, int _id)
    {
        position = _position;
        id = _id;
    }
}





/*private IEnumerator CreateChunks()
  {
  isCreatingChunks = true;

  while(toCreate.Count > 0)
  {
      chunks[toCreate[0].x, toCreate[0].z].Init();
      toCreate.RemoveAt(0);

      yield return null;
  }

  isCreatingChunks = false;
  }*/

/*private void UpdateChunks()
{
    if(currentChunk == null)
    {
        return;
    }

    Vector3 origin = currentChunk.Origin;

    Vector3 chunkCheck = origin + new Vector3(chunkSize, 0, 0);

    if(renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(chunkOffset, 0 ,0)));
    }

    chunkCheck = origin + new Vector3(chunkSize, 0, chunkSize);

    if (renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(chunkOffset, 0, chunkOffset)));
    }

    chunkCheck = origin + new Vector3(0, 0, chunkSize);

    if (renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(0, 0, chunkOffset)));
    }

    chunkCheck = origin + new Vector3(-chunkSize, 0, chunkSize);

    if (renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(-chunkOffset, 0, chunkOffset)));
    }

    chunkCheck = origin + new Vector3(-chunkSize, 0, 0);

    if (renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(-chunkOffset, 0, 0)));
    }

    chunkCheck = origin + new Vector3(-chunkSize, 0, -chunkSize);

    if (renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(-chunkOffset, 0, -chunkOffset)));
    }

    chunkCheck = origin + new Vector3(0, 0, -chunkSize);

    if (renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(0, 0, -chunkOffset)));
    }

    chunkCheck = origin + new Vector3(chunkSize, 0, -chunkSize);

    if (renderedChunks.ContainsValue(chunkCheck) == false)
    {
        GenerateChunks(chunkCheck, (origin + new Vector3(chunkOffset, 0, -chunkOffset)));
    }
}*/

/*protected Chunk GenerateChunks(Vector3 origin, Vector3 pos)
{
    if (noiseMap.GetLength(0) < origin.x)
    {
        Debug.Log("Out of range");
        return null;
    }
    else if (noiseMap.GetLength(1) < origin.y)
    {
        Debug.Log("Out of range");
        return null;
    }

    Chunk chunk = Instantiate(chunkPrefab) as Chunk;
    chunk.name = "Chunk";
    chunk.transform.SetParent(transform, true);

    chunk.Init();
    GenerateChunk(chunk, noiseMap);
    renderedChunks.Add(chunk, origin);

    return chunk;
}
protected void GenerateChunk(Chunk chunk, float[,] noiseMap)
{
    for (int x = 0; x < chunk.Width; x++)
    {
        for (int y = 0; y < chunk.Height; y++)
        {
            if ((x + chunk.Origin.x) < 0 || noiseMap.GetLength(0) < (x + chunk.Origin.x))
            {
                Debug.Log("Out of range");

                physicsChunks.Remove(chunk);
                //Destroy(chunk.gameObject);
                return;
            }
            else if ((y + chunk.Origin.y) < 0 || noiseMap.GetLength(1) < (y + chunk.Origin.y))
            {
                Debug.Log("Out of range");
                physicsChunks.Remove(chunk);
                //Destroy(chunk.gameObject);
                return;
            }

            chunk.Data[x, y] = noiseMap[Mathf.FloorToInt(x + chunk.Origin.x), Mathf.FloorToInt(y + chunk.Origin.y)];
        }
    }

   // chunk.GenerateMesh(4, 5);
}*/