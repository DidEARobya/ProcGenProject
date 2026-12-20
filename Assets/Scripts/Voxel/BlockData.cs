using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

[System.Serializable]
public class BlockData
{
    [FormerlySerializedAs("blockName")]
    public string BlockName;

    [FormerlySerializedAs("isWater")]
    public bool IsWater;
    [FormerlySerializedAs("isSolid")]
    public bool IsSolid;
    [FormerlySerializedAs("hasVisibleNeighbors")]
    public bool HasVisibleNeighbors;

    [FormerlySerializedAs("farmedBlock")]
    public int FarmedBlock;
    [FormerlySerializedAs("displayImage")]
    public Sprite DisplayImage;
    [FormerlySerializedAs("stackSize")]
    public int StackSize;

    [FormerlySerializedAs("destroyTime")]
    public float DestroyTime;

    [FormerlySerializedAs("backFaceTexture")]
    [Header("Texture Values")]
    public int BackFaceTexture;
    [FormerlySerializedAs("frontFaceTexture")]
    public int FrontFaceTexture;
    [FormerlySerializedAs("topFaceTexture")]
    public int TopFaceTexture;
    [FormerlySerializedAs("bottomFaceTexture")]
    public int BottomFaceTexture;
    [FormerlySerializedAs("leftFaceTexture")]
    public int LeftFaceTexture;
    [FormerlySerializedAs("rightFaceTexture")]
    public int RightFaceTexture;

    public int GetTextureID(int faceIndex)
    {
        switch(faceIndex)
        {
            case 0:
                return BackFaceTexture;
            case 1:
                return FrontFaceTexture;
            case 2:
                return TopFaceTexture;
            case 3:
                return BottomFaceTexture;
            case 4:
                return LeftFaceTexture;
            case 5:
                return RightFaceTexture;

        }

        Debug.Log("No texture");
        return 0;
    }
}
