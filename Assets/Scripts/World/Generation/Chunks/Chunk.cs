using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using Unity.VisualScripting;
using UnityEngine;

public class Chunk
{
    public ChunkVector mapPosition;
    public ChunkData data;

    GameObject chunkObject;
    public Vector3Int position;

    MeshFilter meshFilter;
    Renderer meshRenderer;

    WorldManager worldManager;
    WorldData worldData;

    ChunkLoader chunkLoader;

    protected int width;
    protected int height;

    int vIndex = 0;

    Material[] materials = new Material[3];
    private List<Vector3> verts = new List<Vector3>();
    private List<int> tris = new List<int>();
    private List<int> transparentTris = new List<int>();
    private List<int> waterTris = new List<int>();
    private List<Vector2> uvs = new List<Vector2>();
    private List<Vector3> normals = new List<Vector3>();

    public int[,,] voxelMap;
    private bool _isActive;
    private volatile bool isMapPopulated;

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

    public Chunk(ChunkData _data)
    {
        data = _data;
        width = data.width;
        height = data.height;
        mapPosition = data.mapPosition;

        worldManager = WorldManager.instance;
        worldData = worldManager.worldData;
        chunkLoader = ChunkLoader.instance;

        chunkObject = new GameObject();
        chunkObject.transform.SetParent(worldManager.transform);
        chunkObject.transform.position = new Vector3(mapPosition.x * width, 0f, mapPosition.z * width);
        chunkObject.name = "Chunk: " + chunkObject.transform.position.x + "_" + chunkObject.transform.position.z;

        chunkObject.SetActive(false);
        _isActive = false;

        position = Vector3Int.FloorToInt(chunkObject.transform.position);
        data.position = position;

        meshFilter = chunkObject.AddComponent<MeshFilter>();
        meshRenderer = chunkObject.AddComponent<MeshRenderer>();

        materials[0] = worldManager.blockMaterial;
        materials[1] = worldManager.transparentBlockMaterial;
        materials[2] = worldManager.waterMaterial;

        meshRenderer.materials = materials;

        lock (chunkLoader.loadThreadLock)
        {
            chunkLoader.toLoad.Add(this);
        }
    }

    public void UpdateChunk()
    {
        // LoadChunk queues an update once the map is ready
        if (isMapPopulated == false)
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

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int z = 0; z < width; z++)
                    {
                        if (worldManager.blockData[voxelMap[x, y, z]].isSolid == true)
                        {
                            AddVoxel(new Vector3Int(x, y, z));
                        }
                    }
                }
            }
        }

        _IsBuilt = true;

        lock (chunkLoader.toDraw)
        {
            chunkLoader.toDraw.Enqueue(this);
        }
    }

    private void ApplyModifications()
    {
        List<VoxelMod> mods = chunkLoader.TakeModifications(mapPosition);

        if (mods == null)
        {
            return;
        }

        foreach (VoxelMod mod in mods)
        {
            Vector3Int local = mod.position - position;

            if (isVoxelInChunk(local.x, local.y, local.z) == false)
            {
                continue;
            }

            voxelMap[local.x, local.y, local.z] = mod.id;
        }
    }

    // Rebuilds the mesh with any structure blocks that have arrived since the last build
    public void QueueRebuild()
    {
        Interlocked.Increment(ref _RebuildsQueued);

        lock (chunkLoader.updateThreadLock)
        {
            if (chunkLoader.toUpdate.Contains(this) == true)
            {
                return;
            }

            // Visible chunks skip the queue of first builds, the rest wait their turn so builds aren't starved
            if (_isActive == true)
            {
                chunkLoader.toUpdate.Insert(0, this);
                return;
            }

            chunkLoader.toUpdate.Add(this);
        }
    }

    public bool LoadChunk()
    {
        if(data.isLoaded == false)
        {
            voxelMap = data.PopulateVoxelMap();
        }
        else
        {
            voxelMap = data.voxelMap;
        }

        if (voxelMap == null)
        {
            return false;
        }

        isMapPopulated = true;

        lock (chunkLoader.updateThreadLock)
        {
            chunkLoader.toUpdate.Add(this);
        }

        return true;
    }

    protected bool CheckIfVoxelHasVisibleNeighbors(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        if (isVoxelInChunk(x, y, z) == false)
        {
            return chunkLoader.CheckForVisibleVoxel(pos + position);
        }

        return WorldManager.instance.blockData[voxelMap[x, y, z]].hasVisibleNeighbors;
    }

    protected bool CheckVoxelIsWater(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        if (isVoxelInChunk(x, y, z) == false)
        {
            return chunkLoader.CheckForWaterVoxel(pos + position);
        }

        return WorldManager.instance.blockData[voxelMap[x, y, z]].isWater;
    }
    public int GetVoxelFromVector3(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        x -= position.x;
        z -= position.z;

        if(x < 0 || x > worldData.worldSizeInVoxels || z < 0 || z > worldData.worldSizeInVoxels || y > worldData.chunkHeight)
        {
            return 0;
        }

        return voxelMap[x, y, z];
    }
    protected void AddVoxel(Vector3Int pos)
    {
        int x = pos.x;
        int y = pos.y;
        int z = pos.z;

        int blockID = voxelMap[x, y, z];
        bool hasVisibleNeighbors = worldManager.blockData[blockID].hasVisibleNeighbors;

        for (int i = 0; i < 6; i++)
        {
            if (CheckIfVoxelHasVisibleNeighbors(pos + VoxelData.faceChecks[i]) == true)
            {
                if(blockID == 9 && CheckVoxelIsWater(pos + VoxelData.faceChecks[i]) == true)
                {
                    
                }
                else
                {
                    for (int u = 0; u < 4; u++)
                    {
                        verts.Add(pos + VoxelData.voxelVerts[VoxelData.voxelTris[i, u]]);
                        normals.Add(VoxelData.faceChecks[i]);
                    }

                    AddTexture(WorldManager.instance.blockData[blockID].GetTextureID(i));


                    if (hasVisibleNeighbors == false)
                    {
                        tris.Add(vIndex);
                        tris.Add(vIndex + 1);
                        tris.Add(vIndex + 2);
                        tris.Add(vIndex + 2);
                        tris.Add(vIndex + 1);
                        tris.Add(vIndex + 3);
                    }
                    else
                    {
                        if (blockID == 9)
                        {
                            waterTris.Add(vIndex);
                            waterTris.Add(vIndex + 1);
                            waterTris.Add(vIndex + 2);
                            waterTris.Add(vIndex + 2);
                            waterTris.Add(vIndex + 1);
                            waterTris.Add(vIndex + 3);
                        }
                        else
                        {
                            transparentTris.Add(vIndex);
                            transparentTris.Add(vIndex + 1);
                            transparentTris.Add(vIndex + 2);
                            transparentTris.Add(vIndex + 2);
                            transparentTris.Add(vIndex + 1);
                            transparentTris.Add(vIndex + 3);
                        }
                    }

                    vIndex += 4;
                }
            }
        }
    }

    void AddTexture(int texID)
    {
        float y = texID / VoxelData.TextureAtlasSize;
        float x = texID - (y * VoxelData.TextureAtlasSize);

        x *= VoxelData.NormalisedBlockTextureSize;
        y *= VoxelData.NormalisedBlockTextureSize;

        y = 1f - y - VoxelData.NormalisedBlockTextureSize;

        uvs.Add(new Vector2(x, y));
        uvs.Add(new Vector2(x, y + VoxelData.NormalisedBlockTextureSize));
        uvs.Add(new Vector2(x + VoxelData.NormalisedBlockTextureSize, y));
        uvs.Add(new Vector2(x + VoxelData.NormalisedBlockTextureSize, y + VoxelData.NormalisedBlockTextureSize));
    }

    bool isVoxelInChunk(int x, int y, int z)
    {
        if(x < 0 || x > worldData.chunkWidth - 1 || y < 0 || y > worldData.chunkHeight - 1 || z < 0 || z > worldData.chunkWidth - 1)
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

        if(y > height - 1)
        {
            return false;
        }

        Vector3Int itemPos = new Vector3Int(x, y, z);
        int oldData = 0;

        x -= position.x;
        z -= position.z;

        if (voxelMap[x, y, z] != 0)
        {
            oldData = voxelMap[x, y, z];
        }

        voxelMap[x, y, z] = data;

        if(oldData != 0 && voxelMap[x, y, z] == 0)
        {
            SpawnItem(oldData, itemPos);
        }

        lock (chunkLoader.updateThreadLock)
        {
            chunkLoader.toUpdate.Insert(0, this);
            UpdateSurroundingVoxels(x, y, z);
        }

        return true;
    }

    private void SpawnItem(int blockID, Vector3Int pos)
    {
        GameObject newItem = new GameObject();
        newItem.transform.position = new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f);
        newItem.name = worldManager.blockData[blockID].blockName + " Item";

        Item item = newItem.AddComponent<Item>();
        item.Init(chunkLoader ,blockID, worldManager.blockData[blockID].displayImage);
    }
    protected void UpdateSurroundingVoxels(int x, int y, int z)
    {
        Vector3Int currentVoxel = new Vector3Int(x, y, z);

        for (int i = 0; i < 6; i++)
        {
            Vector3Int temp = currentVoxel + VoxelData.faceChecks[i];

            if(isVoxelInChunk(temp.x, temp.y, temp.z) == false)
            {
                chunkLoader.toUpdate.Add(chunkLoader.GetChunkFromVector3(temp + position));
            }
        }
    }

    public ChunkData SaveChunk()
    {
        Object.Destroy(chunkObject.gameObject);

        // Destroy is deferred, so clear this now to stop a queued draw creating a new mesh
        meshFilter = null;

        if (_Mesh != null)
        {
            Object.Destroy(_Mesh);
            _Mesh = null;
        }

        if(voxelMap != null)
        {
            data.voxelMap = voxelMap;
        }

        return data;
    }
    public void CreateMesh()
    {
        if (meshFilter == null)
        {
            return;
        }

        if (_Mesh == null)
        {
            _Mesh = new Mesh();
            meshFilter.sharedMesh = _Mesh;
        }

        lock (_MeshLock)
        {
            _Mesh.Clear();
            _Mesh.vertices = verts.ToArray();

            _Mesh.subMeshCount = 3;
            _Mesh.SetTriangles(tris.ToArray(), 0);
            _Mesh.SetTriangles(transparentTris.ToArray(), 1);
            _Mesh.SetTriangles(waterTris.ToArray(), 2);

            _Mesh.uv = uvs.ToArray();
            _Mesh.normals = normals.ToArray();

            _DrawnFor = _BuiltFor;
        }

        _IsDrawn = true;
    }

    public void ClearMeshData()
    {
        vIndex = 0;
        verts.Clear();
        tris.Clear();
        transparentTris.Clear();
        waterTris.Clear();
        uvs.Clear();
        normals.Clear();
    }
    public bool isActive
    {
        get { return _isActive; }
        set 
        { 
            _isActive = value;

            if(chunkObject != null)
            {
                chunkObject.SetActive(value);
            }
        }
    }
    public int LoadStage
    {
        get
        {
            int stage = 0;

            if (isMapPopulated == true)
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

    public bool isEditable
    {
        get 
        { 
            if(isMapPopulated == false)
            {
                return false;
            }

            return true;
        }
    }
}

public class ChunkVector
{
    public int x;
    public int z;

    public ChunkVector()
    {
        x = 0;
        z = 0;
    }
    public ChunkVector(int _x, int _z)
    {
        x = _x;
        z = _z;
    }
    public ChunkVector(Vector3Int pos)
    {
        int _x = pos.x;
        int _z = pos.z;

        x = _x / WorldManager.instance.worldData.chunkWidth;
        z = _z / WorldManager.instance.worldData.chunkWidth;
    }
    public bool Equals(ChunkVector other)
    {
        if(other == null)
        {
            return false;
        }

        if(other.x == x && other.z == z)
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