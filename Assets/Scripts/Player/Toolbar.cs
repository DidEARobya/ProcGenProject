using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using TMPro;
using Unity.Loading;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;
using UnityEngine.Serialization;

public class Toolbar : MonoBehaviour
{
    private KeyCode _KeyPressed = new KeyCode();

    [FormerlySerializedAs("toolbar")]
    [SerializeField]
    public GameObject ToolbarObject;
    [FormerlySerializedAs("slots")]
    [SerializeField]
    public GameObject[] Slots;

    [FormerlySerializedAs("emptySlot")]
    [SerializeField]
    public Sprite EmptySlot;

    private int[] _ItemIndex;
    private int _SelectedBlockIndex;
    private int _CurrentBlockIndex;

    private WorldManager _WorldManager;
    private PlayerController _PlayerController;

    [FormerlySerializedAs("currentItem")]
    public byte CurrentItem;

    [FormerlySerializedAs("isCreative")]
    public bool IsCreative;

    private void Start()
    {
        _ItemIndex = new int[Slots.Length];
        _WorldManager = WorldManager.Instance;
        _PlayerController = WorldManager.Instance.Player.gameObject.GetComponent<PlayerController>();
        _PlayerController.Toolbar = this;

        if(IsCreative == true)
        {
            CreativeMode();
        }
    }
    private void Update()
    {
        Inputs();
    }

    private void CreativeMode()
    {
        AddItem(1, 1);
        AddItem(2, 1);
        AddItem(3, 1);
        AddItem(4, 1);
        AddItem(5, 1);
    }
    public bool AddItem(int item, int amount)
    {
        TextMeshProUGUI amountText = null;
        int current;
        bool isParsed;

        for (int i = 0; i < Slots.Length; i++)
        {
            if (_ItemIndex[i] == item)
            {
                amountText = Slots[i].transform.Find("Amount").GetComponent<TextMeshProUGUI>();

                isParsed = int.TryParse(amountText.text, out current);

                if (isParsed == true && current < _WorldManager.BlockData[item].StackSize)
                {
                    current += amount;
                    amountText.text = current.ToString();

                    return true;
                }

            }
        }

        for(int i = 0; i < Slots.Length; i++)
        {
            if (_ItemIndex[i] == 0)
            {
                _ItemIndex[i] = item;

                amountText = Slots[i].transform.Find("Amount").GetComponent<TextMeshProUGUI>();

                current = amount;
                amountText.text = current.ToString();

                Slots[i].GetComponent<UnityEngine.UI.Image>().sprite = _WorldManager.BlockData[item].DisplayImage;

                return true;
            }
        }

        return false;
    }

    public void RemoveItem(int item, int amount)
    {
        if (item == 0)
        {
            return;
        }

        for (int i = 0; i < _ItemIndex.Length; i++)
        {
            if (_ItemIndex[i] == item)
            {
                TextMeshProUGUI text = Slots[i].transform.Find("Amount").GetComponent<TextMeshProUGUI>();

                int current = int.Parse(text.text);

                if (current - amount <= 0)
                {
                    _ItemIndex[i] = 0;
                    Slots[i].GetComponent<UnityEngine.UI.Image>().sprite = EmptySlot;
                    text.text = " ";
                }
                else
                {
                    text.text = (current - amount).ToString();
                }

                break;
            }
        }
    }

    public void RemoveItemAtSlot(int slot, int amount)
    {
        if (slot == 0 || _ItemIndex[slot - 1] == 0)
        {
            return;
        }

        TextMeshProUGUI text = Slots[slot - 1].transform.Find("Amount").GetComponent<TextMeshProUGUI>();

        int current = int.Parse(text.text);

        if (current - amount <= 0)
        {
            _ItemIndex[slot - 1] = 0;
            Slots[slot - 1].GetComponent<UnityEngine.UI.Image>().sprite = EmptySlot;
            text.text = " ";
        }
        else
        {
            text.text = (current - amount).ToString();
        }
    }

    private void OnGUI()
    {
        Event keyPress = Event.current;

        if (keyPress.isKey)
        {
            _KeyPressed = keyPress.keyCode;
        }
    }

    private void Inputs()
    {
        _SelectedBlockIndex = 0;

        if(_KeyPressed != KeyCode.None)
        {
            switch(_KeyPressed)
            {
                case KeyCode.G:
                    RemoveItemAtSlot(_CurrentBlockIndex, 1);
                    break;
                case KeyCode.H:
                    CreativeMode();
                    break;

                case KeyCode.Alpha1:
                    _SelectedBlockIndex = 1;
                    break;
                case KeyCode.Alpha2:
                    _SelectedBlockIndex = 2;
                    break;
                case KeyCode.Alpha3:
                    _SelectedBlockIndex = 3;
                    break;
                case KeyCode.Alpha4:
                    _SelectedBlockIndex = 4;
                    break;
                case KeyCode.Alpha5:
                    _SelectedBlockIndex = 5;
                    break;
                case KeyCode.Alpha6:
                    _SelectedBlockIndex = 6;
                    break;
                case KeyCode.Alpha7:
                    _SelectedBlockIndex = 7;
                    break;
                case KeyCode.Alpha8:
                    _SelectedBlockIndex = 8;
                    break;
                case KeyCode.Alpha9:
                    _SelectedBlockIndex = 9;
                    break;
            }

            _KeyPressed = KeyCode.None;
        }

        if(_SelectedBlockIndex != 0 && _SelectedBlockIndex != _CurrentBlockIndex)
        {
            if(_CurrentBlockIndex != 0)
            {
                Slots[_CurrentBlockIndex - 1].transform.Find("Border").gameObject.SetActive(false);
            }

            _CurrentBlockIndex = _SelectedBlockIndex;
            _PlayerController.ToolbarIndex = _CurrentBlockIndex;

            Slots[_CurrentBlockIndex - 1].transform.Find("Border").gameObject.SetActive(true);
        }

        if(_CurrentBlockIndex != 0 && _ItemIndex[_CurrentBlockIndex - 1] != 0)
        {
            _PlayerController.SelectedBlockIndex = _ItemIndex[_CurrentBlockIndex - 1];
            return;
        }

        _PlayerController.SelectedBlockIndex = 0;
    }
}
