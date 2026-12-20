using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Binds the world settings menu controls to WorldSettings.Options, keeping every value in its allowed range
public class WorldSettingsMenu : MonoBehaviour
{
    [Header("World")]
    [SerializeField]
    private TMP_InputField _SeedInput;
    [SerializeField]
    private Button _RandomSeedButton;

    [Header("Terrain")]
    [SerializeField]
    private SliderOption _TerrainScale;
    [SerializeField]
    private SliderOption _MountainHeight;
    [SerializeField]
    private SliderOption _Roughness;
    [SerializeField]
    private SliderOption _OceanAmount;

    [Header("Performance")]
    [SerializeField]
    private SliderOption _ViewDistance;
    [SerializeField]
    private SliderOption _LoadDistance;
    [SerializeField]
    private Toggle _Threading;

    [Header("Actions")]
    [SerializeField]
    private Button _ResetButton;
    [SerializeField]
    private Button _GenerateButton;
    [SerializeField]
    private Button _QuitButton;

    private WorldSettings _Settings;
    private bool _IsBound;

    private WorldOptions Options
    {
        get { return _Settings.Options; }
    }

    private void Start()
    {
        _Settings = WorldSettings.Instance;

        if (_Settings == null)
        {
            Debug.LogError("WorldSettingsMenu: no WorldSettings in the scene");
            enabled = false;
            return;
        }

        if (HasAllReferences() == false)
        {
            Debug.LogError("WorldSettingsMenu: a control is not assigned on " + name);
            enabled = false;
            return;
        }

        Bind();
        RefreshAll();
    }

    private void OnDestroy()
    {
        if (_IsBound == false)
        {
            return;
        }

        _SeedInput.onEndEdit.RemoveListener(OnSeedEdited);
        _RandomSeedButton.onClick.RemoveListener(OnRandomSeed);

        _TerrainScale.ValueChanged -= OnTerrainScaleChanged;
        _MountainHeight.ValueChanged -= OnMountainHeightChanged;
        _Roughness.ValueChanged -= OnRoughnessChanged;
        _OceanAmount.ValueChanged -= OnOceanAmountChanged;
        _ViewDistance.ValueChanged -= OnViewDistanceChanged;
        _LoadDistance.ValueChanged -= OnLoadDistanceChanged;
        _Threading.onValueChanged.RemoveListener(OnThreadingChanged);

        _ResetButton.onClick.RemoveListener(OnReset);
        _GenerateButton.onClick.RemoveListener(OnGenerate);
        _QuitButton.onClick.RemoveListener(OnQuit);
    }

    private bool HasAllReferences()
    {
        Object[] references =
        {
            _SeedInput, _RandomSeedButton,
            _TerrainScale, _MountainHeight, _Roughness, _OceanAmount,
            _ViewDistance, _LoadDistance, _Threading,
            _ResetButton, _GenerateButton, _QuitButton
        };

        foreach (Object reference in references)
        {
            if (reference == null)
            {
                return false;
            }
        }

        return true;
    }

    private void Bind()
    {
        _SeedInput.onEndEdit.AddListener(OnSeedEdited);
        _RandomSeedButton.onClick.AddListener(OnRandomSeed);

        _TerrainScale.ValueChanged += OnTerrainScaleChanged;
        _MountainHeight.ValueChanged += OnMountainHeightChanged;
        _Roughness.ValueChanged += OnRoughnessChanged;
        _OceanAmount.ValueChanged += OnOceanAmountChanged;
        _ViewDistance.ValueChanged += OnViewDistanceChanged;
        _LoadDistance.ValueChanged += OnLoadDistanceChanged;
        _Threading.onValueChanged.AddListener(OnThreadingChanged);

        _ResetButton.onClick.AddListener(OnReset);
        _GenerateButton.onClick.AddListener(OnGenerate);
        _QuitButton.onClick.AddListener(OnQuit);

        _IsBound = true;
    }

    // Slider limits come from the option classes, so the menu can never offer an unsupported value
    private void RefreshAll()
    {
        Options.Clamp();
        TerrainShapeOptions terrain = Options.Terrain;

        _SeedInput.SetTextWithoutNotify(Options.Seed.ToString());

        _TerrainScale.Configure(TerrainShapeOptions.MinTerrainScale, TerrainShapeOptions.MaxTerrainScale, false, terrain.TerrainScale);
        _MountainHeight.Configure(TerrainShapeOptions.MinMountainHeight, TerrainShapeOptions.MaxMountainHeight, false, terrain.MountainHeight);
        _Roughness.Configure(TerrainShapeOptions.MinRoughness, TerrainShapeOptions.MaxRoughness, false, terrain.Roughness);
        _OceanAmount.Configure(TerrainShapeOptions.MinOceanAmount, TerrainShapeOptions.MaxOceanAmount, false, terrain.OceanAmount);

        _ViewDistance.Configure(WorldOptions.MinViewDistance, WorldOptions.MaxViewDistance, true, Options.ViewDistance);
        RefreshLoadDistance();

        _Threading.SetIsOnWithoutNotify(Options.EnableThreading);
    }

    private void RefreshLoadDistance()
    {
        _LoadDistance.Configure(Options.MinLoadDistance, WorldOptions.MaxLoadDistance, true, Options.LoadDistance);
    }

    private void OnSeedEdited(string text)
    {
        if (SeedUtility.TryParse(text, out int seed) == false)
        {
            return;
        }

        Options.Seed = seed;
    }

    private void OnRandomSeed()
    {
        Options.Seed = SeedUtility.CreateRandom();
        _SeedInput.SetTextWithoutNotify(Options.Seed.ToString());
    }

    private void OnTerrainScaleChanged(float value)
    {
        Options.Terrain.TerrainScale = value;
        Options.Clamp();
    }

    private void OnMountainHeightChanged(float value)
    {
        Options.Terrain.MountainHeight = value;
        Options.Clamp();
    }

    private void OnRoughnessChanged(float value)
    {
        Options.Terrain.Roughness = value;
        Options.Clamp();
    }

    private void OnOceanAmountChanged(float value)
    {
        Options.Terrain.OceanAmount = value;
        Options.Clamp();
    }

    private void OnViewDistanceChanged(float value)
    {
        Options.ViewDistance = Mathf.RoundToInt(value);
        Options.Clamp();

        // Raising the view can push the load distance up with it
        RefreshLoadDistance();
    }

    private void OnLoadDistanceChanged(float value)
    {
        Options.LoadDistance = Mathf.RoundToInt(value);
        Options.Clamp();
    }

    private void OnThreadingChanged(bool isOn)
    {
        Options.EnableThreading = isOn;
    }

    private void OnReset()
    {
        Options.ResetToDefaults();
        RefreshAll();
    }

    private void OnGenerate()
    {
        // An empty seed box means a random world
        if (SeedUtility.TryParse(_SeedInput.text, out int seed) == true)
        {
            Options.Seed = seed;
        }
        else
        {
            OnRandomSeed();
        }

        _Settings.GenerateWorld();
    }

    private void OnQuit()
    {
        _Settings.Quit();
    }
}
