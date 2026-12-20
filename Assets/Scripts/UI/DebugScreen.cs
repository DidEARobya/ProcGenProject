using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

public class DebugScreen : MonoBehaviour
{
    protected WorldManager WorldManager;
    protected WorldData WorldData;
    protected ChunkLoader ChunkLoader;
    protected PlayerController PlayerController;

    [FormerlySerializedAs("text")]
    [SerializeField]
    public TextMeshProUGUI Text;
    private GameObject _TextObject;

    private float _FrameRate;
    private float _Timer;

    private int _HalfWorldSizeInChunks;
    private int _HalfWorldSizeInVoxels;

    private void Start()
    {
        WorldManager = WorldManager.Instance;
        WorldData = WorldManager.WorldData;
        ChunkLoader = WorldManager.gameObject.GetComponent<ChunkLoader>();
        PlayerController = WorldManager.Player.GetComponent<PlayerController>();

        _HalfWorldSizeInChunks = WorldData.WorldSizeInChunks / 2;
        _HalfWorldSizeInVoxels = WorldData.WorldSizeInVoxels / 2;

        _TextObject = Text.gameObject;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F3))
        {
            _TextObject.SetActive(_TextObject.activeSelf == false);
        }

        _Timer += Time.deltaTime;

        if (_Timer > 1)
        {
            _FrameRate = (int)(1f / Time.unscaledDeltaTime);
            _Timer = 0;
        }

        if (_TextObject.activeSelf == false)
        {
            return;
        }

        string debugText = "Debugging...";
        debugText += "\n\n";
        debugText += "Threading: " + WorldData.EnableThreading.ToString();
        debugText += "\n";
        debugText += _FrameRate.ToString() + " fps";
        debugText += "\n\n";
        debugText += "XYZ: " + Mathf.FloorToInt((WorldManager.Player.transform.position.x) - _HalfWorldSizeInVoxels) + "," + Mathf.FloorToInt(WorldManager.Player.transform.position.y) + "," + Mathf.FloorToInt((WorldManager.Player.transform.position.z) - _HalfWorldSizeInVoxels);
        debugText += "\n\n";

        if (ChunkLoader.CurrentChunk != null)
        {
            debugText += "Chunk - XZ: ";
            debugText += (ChunkLoader.CurrentChunk.X - _HalfWorldSizeInChunks).ToString() + "," + (ChunkLoader.CurrentChunk.Z - _HalfWorldSizeInChunks).ToString();
        }

        Text.text = debugText;
    }
}
