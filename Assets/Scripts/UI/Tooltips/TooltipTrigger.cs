using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Asks for a tooltip while the pointer is over this element or any of its children
public class TooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField, TextArea]
    private string _Text;

    public static event Action<string, RectTransform> TooltipRequested;
    public static event Action<RectTransform> TooltipCleared;

    public string Text
    {
        get { return _Text; }
        set { _Text = value; }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (string.IsNullOrEmpty(_Text) == true)
        {
            return;
        }

        TooltipRequested?.Invoke(_Text, transform as RectTransform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        TooltipCleared?.Invoke(transform as RectTransform);
    }

    private void OnDisable()
    {
        TooltipCleared?.Invoke(transform as RectTransform);
    }
}
