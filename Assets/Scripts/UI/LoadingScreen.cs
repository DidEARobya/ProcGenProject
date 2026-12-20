using TMPro;
using UnityEngine;

// Shows an ILoadingProgress as a bar and percentage, then hides itself
public class LoadingScreen : MonoBehaviour
{
    [SerializeField, Tooltip("Optional. Must implement ILoadingProgress. Found in the scene if left empty.")]
    private MonoBehaviour _ProgressSource;

    [SerializeField, Tooltip("Stretched horizontally from the left to show progress")]
    private RectTransform _BarFill;

    [SerializeField]
    private TextMeshProUGUI _Label;

    [SerializeField]
    private string _LabelFormat = "LOADING {0}%";

    [SerializeField, Tooltip("Bar fill per second, so it moves smoothly between updates")]
    private float _FillSpeed = 1.5f;

    private ILoadingProgress _Progress;
    private float _TargetProgress;
    private float _ShownProgress;
    private int _ShownPercent = -1;
    private bool _IsComplete;

    private void Awake()
    {
        _Progress = FindProgressSource();

        if (_Progress == null)
        {
            Debug.LogError("LoadingScreen: no ILoadingProgress found, hiding the loading screen");
            gameObject.SetActive(false);
            return;
        }

        _Progress.LoadProgressChanged += OnProgressChanged;
        _Progress.LoadingComplete += OnLoadingComplete;

        SetShownProgress(0f);
    }

    private void Start()
    {
        // Covers a source that finished before this subscribed
        _TargetProgress = _Progress.LoadProgress;
        _IsComplete = _Progress.IsLoaded;
    }

    private void OnDestroy()
    {
        if (_Progress == null)
        {
            return;
        }

        _Progress.LoadProgressChanged -= OnProgressChanged;
        _Progress.LoadingComplete -= OnLoadingComplete;
    }

    private void Update()
    {
        _ShownProgress = Mathf.MoveTowards(_ShownProgress, _TargetProgress, _FillSpeed * Time.unscaledDeltaTime);
        SetShownProgress(_ShownProgress);

        if (_IsComplete == false || _ShownProgress < 1f)
        {
            return;
        }

        gameObject.SetActive(false);
    }

    private ILoadingProgress FindProgressSource()
    {
        if (_ProgressSource != null)
        {
            ILoadingProgress assigned = _ProgressSource as ILoadingProgress;

            if (assigned == null)
            {
                Debug.LogWarning("LoadingScreen: " + _ProgressSource.name + " does not implement ILoadingProgress, searching the scene instead");
            }
            else
            {
                return assigned;
            }
        }

        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>();

        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour is ILoadingProgress progress)
            {
                return progress;
            }
        }

        return null;
    }

    private void OnProgressChanged(float progress)
    {
        _TargetProgress = progress;
    }

    private void OnLoadingComplete()
    {
        _TargetProgress = 1f;
        _IsComplete = true;
    }

    private void SetShownProgress(float progress)
    {
        if (_BarFill != null)
        {
            Vector2 anchorMax = _BarFill.anchorMax;
            anchorMax.x = progress;
            _BarFill.anchorMax = anchorMax;
        }

        int percent = Mathf.FloorToInt(progress * 100f);

        if (_Label == null || percent == _ShownPercent)
        {
            return;
        }

        _ShownPercent = percent;
        _Label.text = string.Format(_LabelFormat, percent);
    }
}
