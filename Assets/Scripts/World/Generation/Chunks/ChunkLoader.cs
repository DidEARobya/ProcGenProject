using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using UnityEngine;
using UnityEngine.XR;


public class ChunkLoader : MonoBehaviour, ITerrainSurface, ILoadingProgress
{
    public static ChunkLoader Instance;

    private Transform _Player;

    // Biomes from StreamingAssets/Biomes, and the shared rules that override their surface
    private BiomeMap _BiomeMap;
    private SurfaceRules _SurfaceRules;

    private WorldManager _WorldManager;
    private WorldData _WorldData;

    // Seeded offset for the vegetation and lode noise
    private float _Offset;

    private TerrainGenerator _Terrain;

    protected float[,] NoiseMap;

    protected int ChunkCount;
    protected int VoxelCount;

    protected int ChunkWidth;
    protected int ChunkHeight;

    protected int LoadDistance;
    protected int ViewDistance;

    private ChunkData[,] _ChunkData;
    private Chunk[,] _Chunks;

    private List<ChunkVector> _ActiveChunks = new List<ChunkVector>();
    private List<ChunkVector> _LoadedChunks = new List<ChunkVector>();

    public ChunkVector CurrentChunk;
    private ChunkVector _LastChunk;

    public Queue<Chunk> ToDraw = new Queue<Chunk>();
    public List<Chunk> ToUpdate = new List<Chunk>();
    public List<Chunk> ToLoad = new List<Chunk>();

    private Queue<Queue<VoxelMod>> _Modifications = new Queue<Queue<VoxelMod>>();
    private bool _ApplyingMods = false;

    // Structure blocks waiting for their chunk's next build, kept until that chunk exists
    private readonly Dictionary<Vector2Int, List<VoxelMod>> _PendingMods = new Dictionary<Vector2Int, List<VoxelMod>>();

    // Structures queued but not yet handed to their chunks
    private int _ModBatchesInFlight;

    private Thread _ChunkUpdateThread;
    public object UpdateThreadLock = new object();

    private Thread _ChunkLoadThread;
    public object LoadThreadLock = new object();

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
        if (Instance != null)
        {
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        if (Instance != this)
        {
            return;
        }

        _WorldManager = WorldManager.Instance;
        _WorldData = _WorldManager.WorldData;
        _Player = _WorldManager.Player.transform;

        _Offset = WorldManager.Instance.GenerateSeedValue();

        ChunkCount = _WorldData.WorldSizeInChunks;
        VoxelCount = _WorldData.WorldSizeInVoxels;

        ChunkWidth = _WorldData.ChunkWidth;
        ChunkHeight = _WorldData.ChunkHeight;

        TerrainSettings terrainSettings = TerrainSettingsLoader.Load(ChunkHeight);
        BiomeDefinition[] biomes = BiomeLoader.Load(ChunkHeight, FindBlockId);
        _BiomeMap = new BiomeMap(biomes, terrainSettings.BiomeBlendWidth, terrainSettings.BiomeBorderJitter);
        _SurfaceRules = new SurfaceRules(terrainSettings.Surface, terrainSettings.SeaLevel, FindBlockId);
        _Terrain = new TerrainGenerator(terrainSettings, _WorldData.TerrainOptions, _WorldData.Seed, _BiomeMap);

        LoadDistance = _WorldData.LoadDistance;
        ViewDistance = _WorldData.ViewDistanceInChunks;

        _ChunkData = new ChunkData[ChunkCount, ChunkCount];
        _Chunks = new Chunk[ChunkCount, ChunkCount];

        if (_WorldData.EnableThreading == true)
        {
            _ChunkUpdateThread = new Thread(new ThreadStart(ThreadedUpdate));
            _ChunkUpdateThread.Start();

            _ChunkLoadThread = new Thread(new ThreadStart(ThreadedLoad));
            _ChunkLoadThread.Start();
        }

        Vector2Int worldCentre = new Vector2Int(VoxelCount / 2, VoxelCount / 2);
        Vector3Int spawn = SpawnFinder.FindSpawn(this, worldCentre, _SpawnSearchRadius, _LandSearchRadius);

        Debug.Log("ChunkLoader: spawning at " + (spawn.x - worldCentre.x) + ", " + spawn.y + ", " + (spawn.z - worldCentre.y));

        _WorldManager.SpawnPosition = spawn;
        _WorldManager.SpawnPlayer(spawn);

        GenerateSpawnChunks(spawn);
    }

    private void Update()
    {
        CurrentChunk = GetChunkVectorFromVector3(_Player.position);

        if (CurrentChunk.Equals(_LastChunk) == false)
        {
            CheckLoadDistance();
            CheckViewDistance();
            _LastChunk = CurrentChunk;
        }

        DrawNextChunk();
        UpdateLoadingProgress();

        if (_WorldData.EnableThreading == false)
        {
            if (ToLoad.Count > 0)
            {
                LoadChunk();
            }

            if (_ApplyingMods == false)
            {
                ApplyModifications();
            }

            if (ToUpdate.Count > 0)
            {
                UpdateChunks();
            }
        }
    }

    private void DrawNextChunk()
    {
        Chunk chunk;

        lock (ToDraw)
        {
            if (ToDraw.Count == 0)
            {
                return;
            }

            chunk = ToDraw.Dequeue();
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
        for (int x = spawnChunk.X - ViewDistance; x < spawnChunk.X + ViewDistance; x++)
        {
            for (int z = spawnChunk.Z - ViewDistance; z < spawnChunk.Z + ViewDistance; z++)
            {
                if (IsChunkInWorld(new ChunkVector(x, z)) == false)
                {
                    continue;
                }

                CreateChunk(x, z);
                _SpawnChunks.Add(_Chunks[x, z]);
            }
        }

        _LastChunk = CurrentChunk;
    }
    private void CreateChunk(int x, int z)
    {
        ChunkVector vector = new ChunkVector(x, z);

        if (_ChunkData[x, z] == null)
        {
            _ChunkData[x, z] = new ChunkData(vector, ChunkWidth, ChunkHeight);
        }

        _Chunks[x, z] = new Chunk(_ChunkData[x, z]);
    }
    private void UpdateChunks()
    {
        Chunk chunk;

        lock (UpdateThreadLock)
        {
            if (ToUpdate.Count == 0)
            {
                return;
            }

            chunk = ToUpdate[0];
            ToUpdate.RemoveAt(0);
        }

        if (chunk == null)
        {
            return;
        }

        // Built outside the lock so edits made during the build are queued again, not lost
        chunk.UpdateChunk();
    }

    private void ThreadedUpdate()
    {
        while (true)
        {
            ApplyModifications();

            if (ToUpdate.Count == 0)
            {
                Thread.Sleep(1);
                continue;
            }

            UpdateChunks();
        }
    }
    private void ThreadedLoad()
    {
        while (true)
        {
            if (ToLoad.Count == 0)
            {
                Thread.Sleep(1);
                continue;
            }

            LoadChunk();
        }
    }
    private void OnApplicationQuit()
    {
        if (_WorldData.EnableThreading == true)
        {
            _ChunkUpdateThread.Abort();
            _ChunkLoadThread.Abort();
        }
    }
    private void OnDisable()
    {
        if (_WorldData.EnableThreading == true)
        {
            _ChunkUpdateThread.Abort();
            _ChunkLoadThread.Abort();
        }
    }
    private void LoadChunk()
    {
        Chunk chunk;

        lock (LoadThreadLock)
        {
            if (ToLoad.Count == 0)
            {
                return;
            }

            chunk = ToLoad[0];
            ToLoad.RemoveAt(0);
        }

        if (chunk == null || chunk.LoadChunk() == true)
        {
            return;
        }

        lock (LoadThreadLock)
        {
            ToLoad.Add(chunk);
        }
    }
    private void ApplyModifications()
    {
        HashSet<Vector2Int> touchedChunks = new HashSet<Vector2Int>();

        while (true)
        {
            Queue<VoxelMod> queue;

            lock (_Modifications)
            {
                if (_Modifications.Count == 0)
                {
                    return;
                }

                queue = _Modifications.Dequeue();
            }

            touchedChunks.Clear();

            lock (_PendingMods)
            {
                while (queue.Count > 0)
                {
                    VoxelMod mod = queue.Dequeue();

                    Vector2Int key = new Vector2Int(Mathf.FloorToInt(mod.Position.x / (float)ChunkWidth), Mathf.FloorToInt(mod.Position.z / (float)ChunkWidth));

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
                Chunk chunk = _Chunks[key.x, key.y];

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
        Vector2Int key = new Vector2Int(chunk.X, chunk.Z);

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
        int x = Mathf.FloorToInt(pos.x / ChunkWidth);
        int z = Mathf.FloorToInt(pos.z / ChunkWidth);

        if (x < 0 || x > _WorldData.WorldSizeInChunks || z < 0 || z > _WorldData.WorldSizeInChunks)
        {
            return null;
        }

        return new ChunkVector(x, z);
    }
    public Chunk GetChunkFromVector3(Vector3 pos)
    {
        int x = Mathf.FloorToInt(pos.x / ChunkWidth);
        int z = Mathf.FloorToInt(pos.z / ChunkWidth);

        if (x < 0 || x > _WorldData.WorldSizeInChunks - 1 || z < 0 || z > _WorldData.WorldSizeInChunks - 1)
        {
            return null;
        }

        return _Chunks[x, z];
    }
    protected void CheckLoadDistance()
    {
        ChunkVector chunkVector = GetChunkVectorFromVector3(_Player.position);
        _LastChunk = CurrentChunk;

        List<ChunkVector> lastLoaded = new List<ChunkVector>(_LoadedChunks);
        _LoadedChunks.Clear();

        List<ChunkVector> toCreate = new List<ChunkVector>();

        for (int x = chunkVector.X - LoadDistance; x < chunkVector.X + LoadDistance; x++)
        {
            for (int z = chunkVector.Z - LoadDistance; z < chunkVector.Z + LoadDistance; z++)
            {
                ChunkVector temp = new ChunkVector(x, z);

                if (IsChunkInWorld(temp))
                {
                    if (_Chunks[x, z] == null)
                    {
                        toCreate.Add(temp);
                    }

                    _LoadedChunks.Add(temp);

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
            CreateChunk(vector.X, vector.Z);
        }

        for (int i = 0; i < lastLoaded.Count; i++)
        {
            _ChunkData[lastLoaded[i].X, lastLoaded[i].Z] = _Chunks[lastLoaded[i].X, lastLoaded[i].Z].SaveChunk();
            _Chunks[lastLoaded[i].X, lastLoaded[i].Z] = null;
            _LoadedChunks.Remove(lastLoaded[i]);
        }
    }
    private static int GetChunkDistanceSquared(ChunkVector a, ChunkVector b)
    {
        int x = a.X - b.X;
        int z = a.Z - b.Z;

        return (x * x) + (z * z);
    }

    protected void CheckViewDistance()
    {
        ChunkVector chunkVector = GetChunkVectorFromVector3(_Player.position);
        _LastChunk = CurrentChunk;

        List<ChunkVector> lastActive = new List<ChunkVector>(_ActiveChunks);
        _ActiveChunks.Clear();

        for (int x = chunkVector.X - ViewDistance; x < chunkVector.X + ViewDistance; x++)
        {
            for (int z = chunkVector.Z - ViewDistance; z < chunkVector.Z + ViewDistance; z++)
            {
                ChunkVector temp = new ChunkVector(x, z);

                if (IsChunkInWorld(temp))
                {
                    if (_Chunks[x, z] != null)
                    {
                        if (_Chunks[x, z].IsActive == false)
                        {
                            _Chunks[x, z].IsActive = true; 
                        }

                        _ActiveChunks.Add(temp);
                    }
                }

                for (int i = 0; i < lastActive.Count; i++)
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
            if (_Chunks[lastActive[i].X, lastActive[i].Z] != null)
            {
                _Chunks[lastActive[i].X, lastActive[i].Z].IsActive = false;
            }

            _ActiveChunks.Remove(lastActive[i]);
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

                if (Perlin.Get3DPerlin(pos, lode.Offset + _Offset, lode.Scale, lode.Threshold) == true)
                {
                    voxelValue = lode.BlockId;
                }
            }
        }

        //Vegetation pass
        if (queueStructures == true && yPos == terrainHeight && HasVegetation(new Vector2Int(pos.x, pos.z), column) == true)
        {
            BiomeVegetation vegetation = biome.Vegetation;
            Queue<VoxelMod> structure = Structures.GenerateVegetation(vegetation.TypeIndex, pos, vegetation.MinSize, vegetation.MaxSize, _WorldData.Seed);

            lock (_Modifications)
            {
                Interlocked.Increment(ref _ModBatchesInFlight);
                _Modifications.Enqueue(structure);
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

        if (Perlin.GetVegetationZoneNoise(column, _Offset, vegetation.ZoneScale) <= vegetation.ZoneThreshold)
        {
            return false;
        }

        return Perlin.GetVegetationDensityNoise(column, _Offset, vegetation.DensityScale) > vegetation.DensityThreshold;
    }

    // Biome files name their blocks, matched against the block list without case
    private int FindBlockId(string blockName)
    {
        if (string.IsNullOrWhiteSpace(blockName) == true)
        {
            return -1;
        }

        BlockData[] blocks = _WorldManager.BlockData;

        for (int i = 0; i < blocks.Length; i++)
        {
            if (string.Equals(blocks[i].BlockName, blockName.Trim(), System.StringComparison.OrdinalIgnoreCase) == true)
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

        if (IsVoxelInWorld(Vector3Int.FloorToInt(pos)) == false)
        {
            return false;
        }

        if (_Chunks[vector.X, vector.Z] != null && _Chunks[vector.X, vector.Z].IsEditable == true)
        {
            return _WorldManager.BlockData[_Chunks[vector.X, vector.Z].GetVoxelFromVector3(Vector3Int.FloorToInt(pos))].IsSolid;
        }

        return _WorldManager.BlockData[GetVoxel(Vector3Int.FloorToInt(pos))].IsSolid;
    }
    public bool CheckForVisibleVoxel(Vector3Int pos)
    {
        ChunkVector vector = new ChunkVector(pos);

        if (IsVoxelInWorld(pos) == false)
        {
            return false;
        }

        Chunk chunk = _Chunks[vector.X, vector.Z];

        if (chunk != null && chunk.IsEditable == true)
        {
            return _WorldManager.BlockData[chunk.GetVoxelFromVector3(pos)].HasVisibleNeighbors;
        }

        return _WorldManager.BlockData[GetVoxel(pos)].HasVisibleNeighbors;
    }
    public bool CheckForWaterVoxel(Vector3Int pos)
    {
        ChunkVector vector = new ChunkVector(pos);

        if (IsVoxelInWorld(pos) == false)
        {
            return false;
        }

        Chunk chunk = _Chunks[vector.X, vector.Z];

        if (chunk != null && chunk.IsEditable == true)
        {
            return _WorldManager.BlockData[chunk.GetVoxelFromVector3(pos)].IsWater;
        }

        return _WorldManager.BlockData[GetVoxel(pos)].IsWater;
    }

    public int GetVoxelFromVector3Int(Vector3Int pos)
    {
        Chunk temp = GetChunkFromVector3(pos);

        if (temp == null)
        {
            return 0;
        }

        return temp.GetVoxelFromVector3(pos);
    }
    protected bool IsChunkInWorld(ChunkVector pos)
    {
        if (pos.X >= 0 && pos.X < ChunkCount && pos.Z >= 0 && pos.Z < ChunkCount)
        {
            return true;
        }

        return false;
    }
    protected bool IsVoxelInWorld(Vector3Int pos)
    {
        if (pos.x >= 0 && pos.x < VoxelCount && pos.y >= 0 && pos.y < ChunkHeight && pos.z >= 0 && pos.z < VoxelCount)
        {
            return true;
        }

        return false;
    }
}

public class VoxelMod
{
    public Vector3Int Position;
    public int Id;

    public VoxelMod(Vector3Int position, int id)
    {
        Position = position;
        Id = id;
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