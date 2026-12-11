using System;
using UnityEngine;
using DG.Tweening;
using Zenject;

[DisallowMultipleComponent]
public class MaterialHighlighter : MonoBehaviour, IActivatable
{
    [SerializeField] private MeshRenderer mesh;
    [SerializeField] private Material activeMaterial;
    [SerializeField] private Material normalMaterial;
    [SerializeField] private bool includeChildren;

    private MeshRenderer[] _renderers;
    private Material[][] _originalMaterials;
    private Material[][] _highlightMaterials;

    private Material _pulseMaterial;
    private Tween _pulseTween;

    private GameObject _arrowPointer;

    private Camera _mainCamera;
    private StepManager _step;

    private bool _initialized;
    private bool _isActive;

    private static readonly int BaseColorId =
        Shader.PropertyToID("_BaseColor");

    private static readonly int ColorId =
        Shader.PropertyToID("_Color");

    [Inject]
    private void Construct(
        Camera mainCamera,
        StepManager step)
    {
        _mainCamera = mainCamera;
        _step = step;
    }

    private void Initialize()
    {
        if (_initialized)
            return;

        if (includeChildren)
        {
            _renderers =
                GetComponentsInChildren<MeshRenderer>(true);
        }
        else
        {
            if (mesh == null)
                mesh = GetComponentInChildren<MeshRenderer>(true);

            _renderers = mesh != null
                ? new[] { mesh }
                : Array.Empty<MeshRenderer>();
        }

        int count = _renderers.Length;

        _originalMaterials = new Material[count][];
        _highlightMaterials = new Material[count][];

        for (int i = 0; i < count; i++)
        {
            Material[] materials =
                _renderers[i].sharedMaterials;

            _originalMaterials[i] = materials;

            _highlightMaterials[i] =
                new Material[materials.Length];

            for (int j = 0; j < materials.Length; j++)
            {
                _highlightMaterials[i][j] = activeMaterial;
            }
        }

        _initialized = true;
    }

    public void Activate()
    {
        if (_isActive || activeMaterial == null)
            return;

        Initialize();

        _isActive = true;

        ApplyHighlight(activeMaterial);

        if (_step != null && !_step.IsExam)
            ShowPointer();
    }

    private void ApplyHighlight(Material material)
    {
        if (material == null)
            return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null)
                continue;

            Material[] materials =
                _highlightMaterials[i];

            for (int j = 0; j < materials.Length; j++)
                materials[j] = material;

            _renderers[i].sharedMaterials = materials;
        }
    }

    public void StartPulse(float duration = 0.8f)
    {
        if (!_isActive || activeMaterial == null)
            return;

        StopPulse();

        int colorId = activeMaterial.HasProperty(BaseColorId)
            ? BaseColorId
            : ColorId;

        if (!activeMaterial.HasProperty(colorId))
            return;

        if (_pulseMaterial == null)
            _pulseMaterial = new Material(activeMaterial);

        ApplyHighlight(_pulseMaterial);

        Color maxColor =
            activeMaterial.GetColor(colorId);

        Color minColor = new Color(
            maxColor.r * 0.15f,
            maxColor.g * 0.15f,
            maxColor.b * 0.15f,
            maxColor.a
        );

        _pulseMaterial.SetColor(colorId, maxColor);

        _pulseTween = DOTween.To(
            () => _pulseMaterial.GetColor(colorId),
            color => _pulseMaterial.SetColor(colorId, color),
            minColor,
            Mathf.Max(0.1f, duration)
        )
        .SetEase(Ease.InOutSine)
        .SetLoops(-1, LoopType.Yoyo);
    }

    public void StopPulse()
    {
        Tween tween = _pulseTween;
        _pulseTween = null;

        tween?.Kill(false);
    }

    public void Deactivate()
    {
        StopPulse();
        HidePointer();

        if (_isActive && _initialized)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null)
                    continue;

                _renderers[i].sharedMaterials =
                    _originalMaterials[i];
            }
        }

        _isActive = false;
    }

    private void ShowPointer()
    {
        if (_arrowPointer != null)
            return;

        GameObject prefab =
            Resources.Load<GameObject>("Pointer");

        if (prefab == null || _mainCamera == null)
            return;

        _arrowPointer = Instantiate(prefab);

        if (_arrowPointer.TryGetComponent<ArrowScaler>(
                out var scaler))
        {
            scaler.TakeCamera(_mainCamera);
        }

        _arrowPointer.transform.SetPositionAndRotation(
            transform.position,
            Quaternion.identity);
    }

    private void HidePointer()
    {
        if (_arrowPointer == null)
            return;

        Destroy(_arrowPointer);

        _arrowPointer = null;
    }

    private void Reset()
    {
        FillFields();
    }

    [ContextMenu(nameof(FillFields))]
    public void FillFields()
    {
        MeshRenderer[] renderers =
            GetComponentsInChildren<MeshRenderer>(true);

        mesh = renderers.Length > 0
            ? renderers[0]
            : null;

        includeChildren = renderers.Length > 1;

        if (mesh != null)
            normalMaterial = mesh.sharedMaterial;

        activeMaterial =
            Resources.Load<Material>("Highlighted");
    }

    private void OnDestroy()
    {
        StopPulse();
        HidePointer();

        if (_pulseMaterial != null)
        {
            Destroy(_pulseMaterial);
            _pulseMaterial = null;
        }
    }
}