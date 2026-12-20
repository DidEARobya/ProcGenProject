using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A slider with a value readout, reporting player changes only
public class SliderOption : MonoBehaviour
{
    [SerializeField]
    private Slider _Slider;
    [SerializeField]
    private TMP_Text _ValueText;

    // Standard .NET number format, such as "0.00" or "0%"
    [SerializeField]
    private string _ValueFormat = "0.00";
    [SerializeField]
    private string _ValueSuffix = "";

    private bool _IsConfiguring;

    public event Action<float> ValueChanged;

    public float Value
    {
        get { return _Slider.value; }
    }

    private void Awake()
    {
        if (_Slider == null)
        {
            Debug.LogError("SliderOption: " + name + " has no slider assigned");
            enabled = false;
            return;
        }

        _Slider.onValueChanged.AddListener(OnSliderChanged);
    }

    private void OnDestroy()
    {
        if (_Slider != null)
        {
            _Slider.onValueChanged.RemoveListener(OnSliderChanged);
        }
    }

    public void Configure(float min, float max, bool wholeNumbers, float value)
    {
        _IsConfiguring = true;

        _Slider.wholeNumbers = wholeNumbers;
        _Slider.minValue = min;
        _Slider.maxValue = max;
        _Slider.SetValueWithoutNotify(value);

        _IsConfiguring = false;
        RefreshText();
    }

    public void SetValue(float value)
    {
        _Slider.SetValueWithoutNotify(value);
        RefreshText();
    }

    private void OnSliderChanged(float value)
    {
        RefreshText();

        if (_IsConfiguring == true)
        {
            return;
        }

        ValueChanged?.Invoke(value);
    }

    private void RefreshText()
    {
        if (_ValueText == null)
        {
            return;
        }

        _ValueText.text = _Slider.value.ToString(_ValueFormat) + _ValueSuffix;
    }
}
