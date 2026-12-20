using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using Unity.VisualScripting.FullSerializer;
using UnityEngine;
using UnityEngine.Serialization;

public class PlayerController : MonoBehaviour
{
    private enum MovementState
    {
        Sneaking,
        Walking,
        Sprinting
    }

    private PlayerBase _PlayerBase;

    [FormerlySerializedAs("lsystem")]
    [SerializeField]
    public L_System LSystem;

    private Transform _CameraTransform;
    private Vector3 _CameraDefaultPos;
    private Vector3 _CameraSneakPos;

    private WorldManager _WorldManager;
    private ChunkLoader _ChunkLoader;

    [FormerlySerializedAs("pauseMenu")]
    [SerializeField]
    public GameObject PauseMenu;

    [FormerlySerializedAs("toolbar")]
    [HideInInspector]
    public Toolbar Toolbar;

    private ILoadingProgress _WorldLoading;
    private bool _IsSpawned;

    [FormerlySerializedAs("highlightBlock")]
    [SerializeField]
    public Transform HighlightBlock;
    protected Vector3Int PlaceBlockPos;

    [FormerlySerializedAs("sneakSpeed")]
    [SerializeField]
    public float SneakSpeed = 1f;
    [FormerlySerializedAs("walkSpeed")]
    [SerializeField]
    public float WalkSpeed = 3f;
    [FormerlySerializedAs("sprintSpeed")]
    [SerializeField]
    public float SprintSpeed = 6f;
    [FormerlySerializedAs("jumpForce")]
    [SerializeField]
    public float JumpForce = 5f;
    [FormerlySerializedAs("reach")]
    [SerializeField]
    public float Reach = 8;

    private MovementState _MovementState;

    private float _Gravity;
    private float _FallingFrom;
    private float _FallDmgMulti = 0.5f;

    [FormerlySerializedAs("playerWidthRadius")]
    public float PlayerWidthRadius = 0.5f;
    [FormerlySerializedAs("playerHeight")]
    public float PlayerHeight = 1.8f;

    private float _Horizontal;
    private float _Vertical;

    private float _Sensitivity = 1.0f;
    private float _Yaw = 0;
    private float _Pitch = 0;

    private Vector3 _Velocity;
    private float _VerticalMomentum;

    [FormerlySerializedAs("checkIncrement")]
    public float CheckIncrement;

    [FormerlySerializedAs("selectedBlockIndex")]
    [HideInInspector]
    public int SelectedBlockIndex = 0;
    [FormerlySerializedAs("toolbarIndex")]
    [HideInInspector]
    public int ToolbarIndex = 0;

    private int _TargetedBlockId;

    [FormerlySerializedAs("isGrounded")]
    public bool IsGrounded;
    private bool _ToJump;
    private bool _ToPlace;

    private float _DestroyTimer;
    private Vector3 _InteractPos;

    private void Start()
    {
        _PlayerBase = GetComponent<PlayerBase>();

        _WorldManager = WorldManager.Instance;
        _ChunkLoader = ChunkLoader.Instance;

        _CameraTransform = Camera.main.transform;
        _CameraDefaultPos = _CameraTransform.localPosition;
        _CameraSneakPos = _CameraDefaultPos + new Vector3(0, -0.1f, 0.3f);

        Cursor.lockState = CursorLockMode.Locked;

        _Gravity = _WorldManager.Gravity;

        _MovementState = MovementState.Walking;

        IsGrounded = false;
        _ToJump = false;
        _ToPlace = true;

        _IsSpawned = false;

        _FallingFrom = 0;

        _WorldLoading = _ChunkLoader;

        if (_WorldLoading.IsLoaded == true)
        {
            OnWorldLoaded();
            return;
        }

        _WorldLoading.LoadingComplete += OnWorldLoaded;
    }

    private void OnDestroy()
    {
        if (_WorldLoading == null)
        {
            return;
        }

        _WorldLoading.LoadingComplete -= OnWorldLoaded;
    }

    // Feet go just inside the top of the block below, where CheckIfGrounded treats the player as landed
    public void PlaceAt(Vector3Int feetBlock)
    {
        transform.position = new Vector3(feetBlock.x + 0.5f, feetBlock.y + PlayerHeight - 0.01f, feetBlock.z + 0.5f);

        _VerticalMomentum = 0;
        _Velocity = Vector3.zero;
        _FallingFrom = 0;
    }

    private void OnWorldLoaded()
    {
        _WorldLoading.LoadingComplete -= OnWorldLoaded;

        _IsSpawned = true;
        IsGrounded = true;
        _FallingFrom = 0;
    }

    private void Update()
    {
        FallingLogic();
        Inputs();
        UpdateInteractPos();

        transform.eulerAngles += new Vector3(0, _Yaw, 0);
        _CameraTransform.eulerAngles += new Vector3(-_Pitch, 0, 0);
    }

    private void FixedUpdate()
    {
        // Held in place, without _Gravity, until the spawn area is loaded
        if (_IsSpawned == false)
        {
            return;
        }

        GetVelocity();

        if (_ToJump == true)
        {
            Jump();
        }

        transform.Translate(_Velocity, Space.World);
    }

    private void FallingLogic()
    {
        if(_IsSpawned == false)
        {
            return;
        }

        if (IsGrounded == false)
        {
            if(_FallingFrom == 0)
            {
                _FallingFrom = transform.position.y;
            }
        }
        else
        {
            if (_FallingFrom != 0)
            {
                float difference = _FallingFrom - transform.position.y;

                int temp = Mathf.FloorToInt(difference / 3);

                if(difference > 0)
                {
                    _PlayerBase.OnHealthUpdate(-(temp * _FallDmgMulti));
                }

                _FallingFrom = 0;
            }
        }
    }
    private void UpdateInteractPos()
    {
        if(_IsSpawned == false)
        {
            return;
        }

        float step = CheckIncrement;
        Vector3Int lastPos = new Vector3Int();

        while(step < Reach)
        {
            Vector3Int pos = Vector3Int.FloorToInt(_CameraTransform.position + (_CameraTransform.forward * step));

            if(_ChunkLoader.CheckForVoxel(pos))
            {
                HighlightBlock.position = new Vector3Int(pos.x, pos.y, pos.z);
                PlaceBlockPos = lastPos;

                _TargetedBlockId = _ChunkLoader.GetVoxelFromVector3Int(pos);

                HighlightBlock.gameObject.SetActive(true);
                return;
            }

            lastPos = pos;
            step += CheckIncrement;
        }

        HighlightBlock.gameObject.SetActive(false);
    }
    private void GetVelocity()
    {
        if(_VerticalMomentum > _Gravity)
        {
            _VerticalMomentum += Time.fixedDeltaTime * _Gravity;
        }

        switch(_MovementState)
        {
            case MovementState.Sneaking:
                _Velocity = ((transform.forward * _Vertical) + (transform.right * _Horizontal)).normalized * Time.fixedDeltaTime * SneakSpeed;
                SneakCheck();
                break;
            case MovementState.Walking:
                _Velocity = ((transform.forward * _Vertical) + (transform.right * _Horizontal)) * Time.fixedDeltaTime * WalkSpeed;
                break;
            case MovementState.Sprinting:
                _Velocity = ((transform.forward * _Vertical) + (transform.right * _Horizontal)).normalized * Time.fixedDeltaTime * SprintSpeed;
                break;
        }

        if ((_Velocity.z > 0 && Front == true) || (_Velocity.z < 0 && Back == true))
        {
            _Velocity.z = 0;
        }

        if ((_Velocity.x > 0 && Right == true) || (_Velocity.x < 0 && Left == true))
        {
            _Velocity.x = 0;
        }

        _Velocity += Vector3.up * _VerticalMomentum * Time.fixedDeltaTime;

        if (_Velocity.y < 0)
        {
            _Velocity.y = CheckIfGrounded(_Velocity.y);
        }
        else if (_Velocity.y > 0)
        {
            _Velocity.y = CheckAbove(_Velocity.y);
        }
    }
    private void Inputs()
    {
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(_IsSpawned == false)
            {
                return;
            }

            PauseMenu.SetActive(true);
            Cursor.lockState = CursorLockMode.Confined;
            Time.timeScale = 0;
        }

        if(_IsSpawned == false || PauseMenu.activeInHierarchy == true)
        {
            return;
        }

        _Horizontal = Input.GetAxis("Horizontal");
        _Vertical = Input.GetAxis("Vertical");

        _Yaw = _Sensitivity * Input.GetAxis("Mouse X");
        _Pitch = _Sensitivity * Input.GetAxis("Mouse Y");
        _Pitch = Mathf.Clamp(_Pitch, -90, 90);

        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            _MovementState = MovementState.Sprinting;
        }

        if (Input.GetKeyUp(KeyCode.LeftShift))
        {
            _MovementState = MovementState.Walking;
        }

        if(Input.GetKeyDown(KeyCode.LeftControl))
        {
            _MovementState = MovementState.Sneaking;
            _CameraTransform.localPosition = _CameraSneakPos;
        }

        if (Input.GetKeyUp(KeyCode.LeftControl))
        {
            _MovementState = MovementState.Walking;
            _CameraTransform.localPosition = _CameraDefaultPos;
        }

        if (IsGrounded == true && Input.GetKey(KeyCode.Space))
        {
            _ToJump = true;
        }

        Interact();
    }

    private void Interact()
    {
        if (HighlightBlock.gameObject.activeSelf == false)
        {
            return;
        }

        if(Input.GetKeyUp(KeyCode.L))
        {
            LSystem.SpawnLSystem(PlaceBlockPos);
        }

        if (Input.GetMouseButton(0))
        {
            if(_TargetedBlockId == 0 )
            {
                return;
            }

            if (_InteractPos != HighlightBlock.transform.position)
            {
                _InteractPos = HighlightBlock.transform.position;
                _DestroyTimer = 0;
            }

            _DestroyTimer += Time.deltaTime;

            if(_DestroyTimer > _WorldManager.BlockData[_TargetedBlockId].DestroyTime)
            {
                DestroyBlock();
            }
        }

        if(Input.GetMouseButtonUp(0))
        {
            _DestroyTimer = 0;
        }

        if (_ToPlace == true && Input.GetMouseButton(1))
        {
            _ToPlace = false;
            Invoke(nameof(PlaceBlock), 0.15f);
        }
    }
    private void DestroyBlock()
    {
        _ChunkLoader.GetChunkFromVector3(HighlightBlock.position).EditVoxel(Vector3Int.FloorToInt(HighlightBlock.position), 0);
        _DestroyTimer = 0;
    }
    private void PlaceBlock()
    {
        if (SelectedBlockIndex == 0)
        {
            _ToPlace = true;
            return;
        }

        int blockX = PlaceBlockPos.x;
        int playerX = Mathf.FloorToInt(transform.position.x);

        int blockZ = PlaceBlockPos.z;
        int playerZ = Mathf.FloorToInt(transform.position.z);

        if (blockX == playerX && blockZ == playerZ)
        {
            int blockY = PlaceBlockPos.y;
            int playerY = Mathf.FloorToInt(transform.position.y);

            if (blockY == playerY || blockY == playerY - 1)
            {
                _ToPlace = true;
                return;
            }
        }

        bool isPlaced = _ChunkLoader.GetChunkFromVector3(PlaceBlockPos).EditVoxel(PlaceBlockPos, SelectedBlockIndex);

        if (isPlaced == true)
        {
            Toolbar.RemoveItemAtSlot(ToolbarIndex, 1);
        }

        _ToPlace = true;
    }
    private void Jump()
    {
        _VerticalMomentum = JumpForce;
        IsGrounded = false;
        _ToJump = false;
    }
    private void SneakCheck()
    {
        if(IsGrounded == false)
        {
            return;
        }

        if((_Velocity.x < 0 && SneakLeft == true) || _Velocity.x > 0 && SneakRight == true)
        {
            _Velocity.x = 0;
        }

        if ((_Velocity.z < 0 && SneakBack == true) || _Velocity.z > 0 && SneakFront == true)
        {
            _Velocity.z = 0;
        }
    }

    private float CheckIfGrounded(float downSpeed)
    {
        if 
            (
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x - PlayerWidthRadius, transform.position.y - PlayerHeight, transform.position.z - PlayerWidthRadius)) && (Left == false && Back == false) ||
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x + PlayerWidthRadius, transform.position.y - PlayerHeight, transform.position.z - PlayerWidthRadius)) && (Right == false && Back == false) ||
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x + PlayerWidthRadius, transform.position.y - PlayerHeight, transform.position.z + PlayerWidthRadius)) && (Right == false && Front == false) ||
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x - PlayerWidthRadius, transform.position.y - PlayerHeight, transform.position.z + PlayerWidthRadius)) && (Left == false && Front == false)
            )
        {
            IsGrounded = true;
            return 0;
        }

        IsGrounded = false;
        return downSpeed;
    }
    private float CheckAbove(float upSpeed)
    {
        if
            (
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x - PlayerWidthRadius, transform.position.y + upSpeed + 0.2f, transform.position.z - PlayerWidthRadius)) && (Left == false && Back == false) ||
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x + PlayerWidthRadius, transform.position.y + upSpeed + 0.2f, transform.position.z - PlayerWidthRadius)) && (Right == false && Back == false) ||
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x + PlayerWidthRadius, transform.position.y + upSpeed + 0.2f, transform.position.z + PlayerWidthRadius)) && (Right == false && Front == false) ||
            _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x - PlayerWidthRadius, transform.position.y + upSpeed + 0.2f, transform.position.z + PlayerWidthRadius)) && (Left == false && Front == false)
            )
        {
            _VerticalMomentum = 0;
            return 0;
        }

        return upSpeed;
    }

    public bool Front
    {
        get 
        {
            if(
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y - 1, transform.position.z + PlayerWidthRadius)) ||
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y, transform.position.z + PlayerWidthRadius))
              )
            {
                return true;
            }

            return false;
        }
    }
    public bool Back
    {
        get
        {
            if (
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y - 1, transform.position.z - PlayerWidthRadius)) ||
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y, transform.position.z - PlayerWidthRadius))
              )
            {
                return true;
            }

            return false;
        }
    }
    public bool Left
    {
        get
        {
            if (
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x - PlayerWidthRadius, transform.position.y - 1, transform.position.z)) ||
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x - PlayerWidthRadius, transform.position.y, transform.position.z))
              )
            {
                return true;
            }

            return false;
        }
    }
    public bool Right
    {
        get
        {
            if (
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x + PlayerWidthRadius, transform.position.y - 1, transform.position.z)) ||
               _ChunkLoader.CheckForVoxel(new Vector3(transform.position.x + PlayerWidthRadius, transform.position.y, transform.position.z))
              )
            {
                return true;
            }

            return false;
        }
    }
    public bool SneakFront
    {
        get
        {
            if(_ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y - PlayerHeight, transform.position.z + 0.05f)) == false)
            {
                return true;
            }

            return false;
        }
    }
    public bool SneakBack
    {
        get
        {
            if(_ChunkLoader.CheckForVoxel(new Vector3(transform.position.x, transform.position.y - PlayerHeight, transform.position.z - 0.05f)) == false)
            {
                return true;
            }

            return false;
        }
    }
    public bool SneakLeft
    {
        get
        {
            if(_ChunkLoader.CheckForVoxel(new Vector3(transform.position.x - 0.05f, transform.position.y - PlayerHeight, transform.position.z)) == false)
            {
                return true;
            }

            return false;
        }
    }
    public bool SneakRight
    {
        get
        {
            if(_ChunkLoader.CheckForVoxel(new Vector3(transform.position.x + 0.05f, transform.position.y - PlayerHeight, transform.position.z)) == false)
            {
                return true;
            }

            return false;
        }
    }
}

