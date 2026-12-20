using Microsoft.Win32.SafeHandles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

public class Item : MonoBehaviour
{
    private PlayerController _Player;

    private WorldManager _WorldManager;
    private ChunkLoader _ChunkLoader;

    private float _LifeSpan = 10f;
    private float _PickUpRadius = 2f;

    private int _BlockIndex;
    private GameObject _AnimationObject;

    private Vector3 _OriginalPos;
    private float _BobbingStrength = 0.25f;

    private float _VerticalMomentum;
    private float _Gravity;
    public void Init(ChunkLoader loader, int index, Sprite sprite)
    {
        _WorldManager =  WorldManager.Instance;
        _ChunkLoader = loader;
        _Gravity = _WorldManager.Gravity;
        _Player = _WorldManager.Player;

        if (_WorldManager.BlockData[index].FarmedBlock == 0)
        {
            _BlockIndex = index;
        }
        else
        {
            _BlockIndex = _WorldManager.BlockData[index].FarmedBlock;
        }

        _AnimationObject = new GameObject();
        _AnimationObject.transform.position = transform.position;
        _AnimationObject.transform.localScale = new Vector3(2, 2, 2);
        _AnimationObject.transform.SetParent(transform, true);

        SpriteRenderer renderer = _AnimationObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;

        _OriginalPos = _AnimationObject.transform.localPosition;

        _WorldManager.Items.Add(this);
    }

    private void Update()
    {
        Animate();
        transform.Translate(GetVelocity(), Space.World);

        CheckIfPickedUp();
    }

    private void CheckIfPickedUp()
    {
        Vector3 pos = transform.position;
        Vector3 playerPos = _Player.transform.position;

        Vector3 distance = playerPos - pos;

        if(distance.magnitude < _PickUpRadius)
        {
            if(_Player.Toolbar.AddItem(_BlockIndex, 1) == true)
            {
                WorldManager.Instance.Items.Remove(this);
                Destroy(gameObject);
            }
        }
    }
    private void Animate()
    {
        Vector3 animPos = new Vector3(_AnimationObject.transform.localPosition.x, _OriginalPos.y + ((float)Math.Sin(Time.time) * _BobbingStrength), _AnimationObject.transform.localPosition.z);
        _AnimationObject.transform.localPosition = animPos;
        _AnimationObject.transform.Rotate(0, 0.1f, 0);
    }
    private Vector3 GetVelocity()
    {
        Vector3 velocity = Vector3.zero;

        if (_VerticalMomentum > _Gravity)
        {
            _VerticalMomentum += Time.fixedDeltaTime * _Gravity;
        }

        velocity += Vector3.up * _VerticalMomentum * Time.fixedDeltaTime;

        if (CheckIfInsideBlock() == true)
        {
            velocity.y += 1;
            return velocity;
        }

        if (velocity.y < 0)
        {
            if(CheckIfGrounded() == true)
            {
                velocity.y = 0;
                return velocity;
            }
        }

        return velocity;
    }
    private bool CheckIfGrounded()
    {
        if(_ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y - 1, transform.position.z)) == true)
        {
            return true;
        }

        return false;
    }
    private bool CheckIfInsideBlock()
    {
        if(_ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y, transform.position.z)) == true)
        {
            return true;
        }

        return false;
    }
    public void TickLifeSpan(float deltaTime)
    {
        _LifeSpan -= deltaTime;

        if(_LifeSpan <= 0)
        {
            WorldManager.Instance.Items.Remove(this);
            Destroy(gameObject);
            return;
        }
    }
}
