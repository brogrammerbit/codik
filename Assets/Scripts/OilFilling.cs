using UnityEngine;
using UnityEngine.Events;
using DG.Tweening;

[DisallowMultipleComponent]
public class OilFilling : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform pourPoint;
    [SerializeField] private Transform oilLevel;
    [SerializeField] private Transform oilSurfacePoint;
    [SerializeField] private Transform oilMaxLevel;
    [SerializeField] private LineRenderer oilStream;
    [SerializeField] private ParticleSystem oilSplash;
    [SerializeField] private AudioSource pouringSound;

    [Header("Filling Settings")]
    [SerializeField, Min(0.1f)]
    private float fillingDuration = 5f;

    [SerializeField, Range(0f, 1f)]
    private float initialFill = 0f;

    [SerializeField, Range(0f, 1f)]
    private float targetFill = 0.8f;

    [Header("Stream Settings")]
    [SerializeField, Min(0.001f)]
    private float streamWidth = 0.005f;

    [SerializeField, Min(0f)]
    private float streamBend = 0.02f;

    [SerializeField, Range(4, 32)]
    private int streamSegments = 16;

    [Header("Oil Waves")]
    [SerializeField] private MeshRenderer oilRenderer;

    [Header("Events")]
    [SerializeField] private UnityEvent onFillingComplete;

    private Vector3 _fullScale;
    private Vector3[] _streamPoints;

    private Material _oilMaterial;

    private Tween _fillingTween;
    private Tween _waveTween;

    private float _currentFill;
    private bool _isFilling;
    private bool _isFilled;
    private bool _initialized;

    private static readonly int RippleAmountId =
        Shader.PropertyToID("_RippleAmount");

    public bool IsFilling => _isFilling;
    public bool IsFilled => _isFilled;
    public float CurrentFill => _currentFill;

    private void Awake()
    {
        if (oilLevel == null ||
            pourPoint == null ||
            oilSurfacePoint == null ||
            oilStream == null)
        {
            Debug.LogError(
                "OilFilling: Missing references.", this);

            enabled = false;
            return;
        }

        CalculateFullScale();

        _streamPoints =
            new Vector3[streamSegments + 1];

        oilStream.useWorldSpace = true;
        oilStream.positionCount = _streamPoints.Length;

        oilStream.startWidth = streamWidth;
        oilStream.endWidth = streamWidth * 0.65f;

        if (oilRenderer == null)
        {
            oilRenderer =
                oilLevel.GetComponentInChildren<MeshRenderer>(true);
        }

        if (oilRenderer != null &&
            oilRenderer.sharedMaterial != null &&
            oilRenderer.sharedMaterial.HasProperty(RippleAmountId))
        {
            _oilMaterial = oilRenderer.material;
            _oilMaterial.SetFloat(RippleAmountId, 0f);
        }

        _initialized = true;

        ResetFilling();
    }

    private void CalculateFullScale()
    {
        _fullScale = oilLevel.localScale;

        if (oilMaxLevel == null)
            return;

        Vector3 currentSurface =
            oilLevel.InverseTransformPoint(
                oilSurfacePoint.position);

        Vector3 targetSurface =
            oilLevel.InverseTransformPoint(
                oilMaxLevel.position);

        if (Mathf.Abs(currentSurface.y) < 0.0001f)
            return;

        float heightMultiplier =
            targetSurface.y / currentSurface.y;

        if (heightMultiplier <= 0f)
        {
            Debug.LogWarning(
                "Oil Max Level has incorrect position.",
                this);

            return;
        }

        _fullScale.y *= heightMultiplier;
    }

    [ContextMenu("Test Filling")]
    public void StartFilling()
    {
        if (!_initialized ||
            !isActiveAndEnabled ||
            _isFilling ||
            _isFilled)
            return;

        _isFilling = true;

        SetWaves(1f, 0.4f);

        oilStream.enabled = true;

        UpdateStream();

        if (oilSplash != null)
            oilSplash.Play();

        if (pouringSound != null)
            pouringSound.Play();

        _fillingTween = DOTween.To(
            () => _currentFill,
            value =>
            {
                SetOilLevel(value);
                UpdateStream();
            },
            Mathf.Max(_currentFill, targetFill),
            fillingDuration
        )
        .SetEase(Ease.Linear)
        .OnComplete(FinishFilling);
    }

    private void SetOilLevel(float fill)
    {
        _currentFill = Mathf.Clamp01(fill);

        Vector3 scale = _fullScale;

        scale.y *= Mathf.Max(_currentFill, 0.0001f);

        oilLevel.localScale = scale;

        bool visible = _currentFill > 0.0001f;

        if (oilLevel.gameObject.activeSelf != visible)
            oilLevel.gameObject.SetActive(visible);
    }

    private void UpdateStream()
    {
        Vector3 start = pourPoint.position;
        Vector3 end = oilSurfacePoint.position;

        Vector3 control =
            Vector3.Lerp(start, end, 0.5f) +
            pourPoint.forward * streamBend;

        for (int i = 0; i < _streamPoints.Length; i++)
        {
            float t = (float)i / streamSegments;
            float u = 1f - t;

            _streamPoints[i] =
                u * u * start +
                2f * u * t * control +
                t * t * end;
        }

        oilStream.SetPositions(_streamPoints);

        if (oilSplash != null)
        {
            oilSplash.transform.SetPositionAndRotation(
                end,
                Quaternion.FromToRotation(
                    Vector3.forward, Vector3.up));
        }
    }

    private void SetWaves(float target, float duration)
    {
        if (_oilMaterial == null)
            return;

        _waveTween?.Kill(false);

        _waveTween = _oilMaterial
            .DOFloat(target, RippleAmountId, duration)
            .SetEase(Ease.InOutSine)
            .OnComplete(() => _waveTween = null);
    }

    private void FinishFilling()
    {
        _fillingTween = null;

        _isFilling = false;
        _isFilled = true;

        StopEffects();

        SetWaves(0f, 1.2f);

        onFillingComplete?.Invoke();
    }

    private void StopEffects()
    {
        if (oilStream != null)
            oilStream.enabled = false;

        if (oilSplash != null)
        {
            oilSplash.Stop(
                true,
                ParticleSystemStopBehavior.StopEmitting);
        }

        if (pouringSound != null)
            pouringSound.Stop();
    }

    private void StopWaves()
    {
        _waveTween?.Kill(false);
        _waveTween = null;

        if (_oilMaterial != null)
            _oilMaterial.SetFloat(RippleAmountId, 0f);
    }

    [ContextMenu("Reset Filling")]
    public void ResetFilling()
    {
        if (!_initialized)
            return;

        _fillingTween?.Kill(false);
        _fillingTween = null;

        _isFilling = false;
        _isFilled = false;

        StopEffects();
        StopWaves();

        if (oilSplash != null)
            oilSplash.Clear(true);

        SetOilLevel(initialFill);
    }

    private void OnDisable()
    {
        _fillingTween?.Kill(false);
        _fillingTween = null;

        _isFilling = false;

        StopEffects();
        StopWaves();
    }

    private void OnDestroy()
    {
        _fillingTween?.Kill(false);
        _waveTween?.Kill(false);

        if (_oilMaterial != null)
            Destroy(_oilMaterial);
    }
}