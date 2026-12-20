using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shows TooltipTrigger text beside the hovered element, flipping sides to stay inside the canvas
public class TooltipView : MonoBehaviour
{
    [SerializeField]
    private RectTransform _Panel;
    [SerializeField]
    private TMP_Text _Label;
    [SerializeField]
    private float _Gap = 16f;

    private RectTransform _Target;
    private readonly Vector3[] _Corners = new Vector3[4];

    private void Awake()
    {
        if (_Panel == null || _Label == null)
        {
            Debug.LogError("TooltipView: panel or label is not assigned");
            enabled = false;
            return;
        }

        _Panel.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        TooltipTrigger.TooltipRequested += Show;
        TooltipTrigger.TooltipCleared += Clear;
    }

    private void OnDisable()
    {
        TooltipTrigger.TooltipRequested -= Show;
        TooltipTrigger.TooltipCleared -= Clear;
    }

    private void Show(string text, RectTransform target)
    {
        if (target == null)
        {
            return;
        }

        _Target = target;
        _Label.text = text;
        _Panel.gameObject.SetActive(true);

        LayoutRebuilder.ForceRebuildLayoutImmediate(_Panel);
        Position();
    }

    private void Clear(RectTransform target)
    {
        if (target != _Target)
        {
            return;
        }

        _Target = null;
        _Panel.gameObject.SetActive(false);
    }

    // Worked out in the panel's parent space, so it suits any canvas render mode
    private void Position()
    {
        RectTransform parent = _Panel.parent as RectTransform;

        if (parent == null)
        {
            return;
        }

        _Target.GetWorldCorners(_Corners);

        Vector3 bottomLeft = parent.InverseTransformPoint(_Corners[0]);
        Vector3 topRight = parent.InverseTransformPoint(_Corners[2]);
        Rect bounds = parent.rect;

        float width = _Panel.rect.width;
        float halfHeight = _Panel.rect.height * 0.5f;
        float middleY = Mathf.Clamp((bottomLeft.y + topRight.y) * 0.5f, bounds.yMin + halfHeight, bounds.yMax - halfHeight);

        if (topRight.x + _Gap + width <= bounds.xMax)
        {
            _Panel.pivot = new Vector2(0f, 0.5f);
            _Panel.localPosition = new Vector3(topRight.x + _Gap, middleY, 0f);
            return;
        }

        _Panel.pivot = new Vector2(1f, 0.5f);
        _Panel.localPosition = new Vector3(bottomLeft.x - _Gap, middleY, 0f);
    }
}
