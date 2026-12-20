using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using Unity.VisualScripting;
using UnityEngine;

public class Chunk
{
    public ChunkVector MapPosition;
    public ChunkData Data;

    private GameObject _ChunkObject;
    public Vector3Int Position;

    private MeshFilter _MeshFilter;
    private Renderer _MeshRenderer;

    private WorldManager _WorldManager;
    private WorldData _WorldData;

    private ChunkLoader _ChunkLoader;

    protected int Width;
    protected int Height;

    private int _VIndex = 0;

    private Material[] _Materials = new Material[3];
    private List<Vector3> _Verts = new List<Vector3>();
    private List<int> _Tris = new List<int>();
    private List<int> _TransparentTris = new List<int>();
    private List<int> _WaterTris = new List<int>();
    private List<Vector2> _Uvs = new List<Vector2>();
    private List<Vector3> _Normals = new List<Vector3>();

    public int[,,] VoxelMap;
    private bool _IsActive;
    private volatile bool _IsMapPopulated;

    private Mesh _Mesh;
    private readonly object _MeshLock = new object();

    // Generated, mesh built, mesh drawn
    public const int LoadStageCount = 3;
    private volatile bool _IsBuilt;
    private volatile bool _IsDrawn;

    // Rebuild requests, and the request each built and drawn mesh covers
    private int _RebuildsQueued;
    private int _BuiltFor;
    private int _DrawnFor;

    public Chunk(ChunkData data)
    {
        Data = data;
        Width = Data.Width;
        Height = Data.Height;
        MapPosition = Data.MapPosition;

        _WorldManager = WorldManager.Instance;
        _WorldData = _WorldManager.WorldData;
        _ChunkLoader = ChunkLoader.Instance;

        _ChunkObject = new GameObject();
        _ChunkObject.transform.SetParent(_WorldManager.transform);
        _ChunkObject.transform.position = new Vector3(MapPosition.X * Width, 0f, MapPosition.Z * Width);
        _ChunkObject.name = "Chunk: " + _ChunkObject.transform.position.x + "_" + _ChunkObject.transform.position.z;

        _ChunkObject.SetActive(false);
        _IsActive = false;

        Position = Vector3Int.FloorToInt(_ChunkObject.transform.position);
        Data.Position = Position;

        _MeshFilter = _ChunkObject.AddComponent<MeshFilter>();
        _MeshRenderer = _ChunkObject.AddComponent<MeshRenderer>();

        _Materials[0] = _WorldManager.BlockMaterial;
        _Materials[1] = _WorldManager.TransparentBlockMaterial;
        _Materials[2] = _WorldManager.WaterMaterial;

        _MeshRenderer.materials = _Materials;

        lock (_ChunkLoader.LoadThreadLock)
        {
            _ChunkLoader.ToLoad.Add(this);
        }
    }

    public void UpdateChunk()
    {
        // LoadChunk queues an update once the map is ready
        if (_IsMapPopulated == false)
        {
            return;
        }

        // Read before taking the blocks, so a request made after this is never marked as built
        int rebuildTarget = Volatile.Read(ref _RebuildsQueued);

        ApplyModifications();

        lock (_MeshLock)
        {
            _BuiltFor = rebuildTarget;

            ClearMeshData();

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    for (int z = 0; z < Width; z++)
                    {
                        if (_WorldManager.BlockData[VoxelMap[x, y, z]].IsSolid == true)
                        {
                            AddVoxel(new Vector3Int(x, y, z));
                        }
                    }
                }
            }
        }

        _IsBuilt = true;

        lock (_ChunkLoader.ToDraw)
        {
            _ChunkLoader.ToDraw.Enqueue(this);
        }
    }

    private void ApplyModifications()
    {
        List<VoxelMod> mods = _ChunkLoader.TakeModifications(MapPosition);

        if (mods == null)
        {
            return;
        }

        foreach (VoxelMod mod in mods)
        {
            Vector3Int local = mod.Position - Position;

            if (IsVoxelInChunk(local.x, local.y, local.z) == false)
            {
                continue;
            }

            VoxelMap[local.x, local.y, local.z] = mod.Id;
        }
    }

    // Rebuilds the mesh with any structure blocks that have arrived since the last build
    public void QueueRebuild()
    {
        Interlocked.Increment(ref _RebuildsQueued);

        lock (_ChunkLoader.UpdateThreadLock)
        {
            if (_ChunkLoader.ToUpdate.Contains(this) == true)
            {
                return;
            }

            // Visible chunks skip the queue of first builds, the rest wait their turn so builds aren't starved
            if (_IsActive == true)
            {
                _ChunkLoader.ToUpdate.Insert(0, this);
                return;
            }

            _ChunkLoader.ToUpdate.Add(this);
        }
    }

    public bool LoadChunk()
    {
        if (Data.IsLoaded == false)
        {
            VoxelMap = Data.PopulateVoxelMap();
        }
        else
        {
            VoxelMap = Data.VoxelMap;
        }

        if (VoxelMap == null)
        {
            return false;
        }

        _IsMapPopulated = true;

        lock (_ChunkLoader.UpdateThreadLock)
        {
            _ChunkLoader.ToUpdate.Add(this);
        }

        return true;
    }

    protected bool CheckIfVoxelHasVisibleNeighbors(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        if (IsVoxelInChunk(x, y, z) == false)
        {
            return _ChunkLoader.CheckForVisibleVoxel(pos + Position);
        }

        return WorldManager.Instance.BlockData[VoxelMap[x, y, z]].HasVisibleNeighbors;
    }

    protected bool CheckVoxelIsWater(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        if (IsVoxelInChunk(x, y, z) == false)
        {
            return _ChunkLoader.CheckForWaterVoxel(pos + Position);
        }

        return WorldManager.Instance.BlockData[VoxelMap[x, y, z]].IsWater;
    }
    public int GetVoxelFromVector3(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        x -= Position.x;
        z -= Position.z;

        if (x < 0 || x > _WorldData.WorldSizeInVoxels || z < 0 || z > _WorldData.WorldSizeInVoxels || y > _WorldData.ChunkHeight)
        {
            return 0;
        }

        return VoxelMap[x, y, z];
    }
    protected void AddVoxel(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        int blockId = VoxelMap[x, y, z];
        bool hasVisibleNeighbors = _WorldManager.BlockData[blockId].HasVisibleNeighbors;

        for (int i = 0; i < 6; i++)
        {
            if (CheckIfVoxelHasVisibleNeighbors(pos + VoxelData.FaceChecks[i]) == true)
            {
                if (blockId == 9 && CheckVoxelIsWater(pos + VoxelData.FaceChecks[i]) == true)
                {
                    
                }
                else
                {
                    for (int u = 0; u < 4; u++)
                    {
                        _Verts.Add(pos + VoxelData.VoxelVerts[VoxelData.VoxelTris[i, u]]);
                        _Normals.Add(VoxelData.FaceChecks[i]);
                    }

                    AddTexture(WorldManager.Instance.BlockData[blockId].GetTextureID(i));


                    if (hasVisibleNeighbors == false)
                    {
                        _Tris.Add(_VIndex);
                        _Tris.Add(_VIndex + 1);
                        _Tris.Add(_VIndex + 2);
                        _Tris.Add(_VIndex + 2);
                        _Tris.Add(_VIndex + 1);
                        _Tris.Add(_VIndex + 3);
                    }
                    else
                    {
                        if (blockId == 9)
                        {
                            _WaterTris.Add(_VIndex);
                            _WaterTris.Add(_VIndex + 1);
                            _WaterTris.Add(_VIndex + 2);
                            _WaterTris.Add(_VIndex + 2);
                            _WaterTris.Add(_VIndex + 1);
                            _WaterTris.Add(_VIndex + 3);
                        }
                        else
                        {
                            _TransparentTris.Add(_VIndex);
                            _TransparentTris.Add(_VIndex + 1);
                            _TransparentTris.Add(_VIndex + 2);
                            _TransparentTris.Add(_VIndex + 2);
                            _TransparentTris.Add(_VIndex + 1);
                            _TransparentTris.Add(_VIndex + 3);
                        }
                    }

                    _VIndex += 4;
                }
            }
        }
    }

    private void AddTexture(int texId)
    {
        float y = texId / VoxelData.TextureAtlasSize;
        float x = texId - (y * VoxelData.TextureAtlasSize);

        x *= VoxelData.NormalisedBlockTextureSize;
        y *= VoxelData.NormalisedBlockTextureSize;

        y = 1f - y - VoxelData.NormalisedBlockTextureSize;

        _Uvs.Add(new Vector2(x, y));
        _Uvs.Add(new Vector2(x, y + VoxelData.NormalisedBlockTextureSize));
        _Uvs.Add(new Vector2(x + VoxelData.NormalisedBlockTextureSize, y));
        _Uvs.Add(new Vector2(x + VoxelData.NormalisedBlockTextureSize, y + VoxelData.NormalisedBlockTextureSize));
    }

    private bool IsVoxelInChunk(int x, int y, int z)
    {
        if (x < 0 || x > _WorldData.ChunkWidth - 1 || y < 0 || y > _WorldData.ChunkHeight - 1 || z < 0 || z > _WorldData.ChunkWidth - 1)
        {
            return false;
        }

        return true;
    }

    public bool EditVoxel(Vector3Int pos, int data)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        if (y > Height - 1)
        {
            return false;
        }

        Vector3Int itemPos = new Vector3Int(x, y, z);
        int oldData = 0;

        x -= Position.x;
        z -= Position.z;

        if (VoxelMap[x, y, z] != 0)
        {
            oldData = VoxelMap[x, y, z];
        }

        VoxelMap[x, y, z] = data;

        if (oldData != 0 && VoxelMap[x, y, z] == 0)
        {
            SpawnItem(oldData, itemPos);
        }

        lock (_ChunkLoader.UpdateThreadLock)
        {
            _ChunkLoader.ToUpdate.Insert(0, this);
            UpdateSurroundingVoxels(x, y, z);
        }

        return true;
    }

    private void SpawnItem(int blockId, Vector3Int pos)
    {
        GameObject newItem = new GameObject();
        newItem.transform.position = new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f);
        newItem.name = _WorldManager.BlockData[blockId].BlockName + " Item";

        Item item = newItem.AddComponent<Item>();
        item.Init(_ChunkLoader, blockId, _WorldManager.BlockData[blockId].DisplayImage);
    }
    protected void UpdateSurroundingVoxels(int x, int y, int z)
    {
        Vector3Int currentVoxel = new Vector3Int(x, y, z);

        for (int i = 0; i < 6; i++)
        {
            Vector3Int temp = currentVoxel + VoxelData.FaceChecks[i];

            if (IsVoxelInChunk(temp.x, temp.y, temp.z) == false)
            {
                _ChunkLoader.ToUpdate.Add(_ChunkLoader.GetChunkFromVector3(temp + Position));
            }
        }
    }

    public ChunkData SaveChunk()
    {
        Object.Destroy(_ChunkObject.gameObject);

        // Destroy is deferred, so clear this now to stop a queued draw creating a new mesh
        _MeshFilter = null;

        if (_Mesh != null)
        {
            Object.Destroy(_Mesh);
            _Mesh = null;
        }

        if (VoxelMap != null)
        {
            Data.VoxelMap = VoxelMap;
        }

        return Data;
    }
    public void CreateMesh()
    {
        if (_MeshFilter == null)
        {
            return;
        }

        if (_Mesh == null)
        {
            _Mesh = new Mesh();
            _MeshFilter.sharedMesh = _Mesh;
        }

        lock (_MeshLock)
        {
            _Mesh.Clear();
            _Mesh.vertices = _Verts.ToArray();

            _Mesh.subMeshCount = 3;
            _Mesh.SetTriangles(_Tris.ToArray(), 0);
            _Mesh.SetTriangles(_TransparentTris.ToArray(), 1);
            _Mesh.SetTriangles(_WaterTris.ToArray(), 2);

            _Mesh.uv = _Uvs.ToArray();
            _Mesh.normals = _Normals.ToArray();

            _DrawnFor = _BuiltFor;
        }

        _IsDrawn = true;
    }

    public void ClearMeshData()
    {
        _VIndex = 0;
        _Verts.Clear();
        _Tris.Clear();
        _TransparentTris.Clear();
        _WaterTris.Clear();
        _Uvs.Clear();
        _Normals.Clear();
    }
    public bool IsActive
    {
        get { return _IsActive; }
        set 
        { 
            _IsActive = value;

            if (_ChunkObject != null)
            {
                _ChunkObject.SetActive(value);
            }
        }
    }
    public int LoadStage
    {
        get
        {
            int stage = 0;

            if (_IsMapPopulated == true)
            {
                stage++;
            }

            if (_IsBuilt == true)
            {
                stage++;
            }

            // Not drawn while a rebuild for incoming structure blocks is outstanding
            if (_IsDrawn == true && _DrawnFor == Volatile.Read(ref _RebuildsQueued))
            {
                stage++;
            }

            return stage;
        }
    }

    public bool IsEditable
    {
        get 
        { 
            if (_IsMapPopulated == false)
            {
                return false;
            }

            return true;
        }
    }
}

public class ChunkVector
{
    public int X;
    public int Z;

    public ChunkVector()
    {
        X = 0;
        Z = 0;
    }
    public ChunkVector(int x, int z)
    {
        X = x;
        Z = z;
    }
    public ChunkVector(Vector3Int pos)
    {
        int x = pos.x;
        int z = pos.z;

        X = x / WorldManager.Instance.WorldData.ChunkWidth;
        Z = z / WorldManager.Instance.WorldData.ChunkWidth;
    }
    public bool Equals(ChunkVector other)
    {
        if (other == null)
        {
            return false;
        }

        if (other.X == X && other.Z == Z)
        {
            return true;
        }

        return false;
    }
}



/*public void PopulateVoxelMap()
{
    for (int y = 0; y < height; y++)
    {
        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < width; z++)
            {
                voxelMap[x, y, z] = chunkLoader.GetVoxel(new Vector3Int(x, y, z) + position);
            }
        }
    }

    isMapPopulated = true;

    chunkLoader.toUpdate.Add(this);
}*/