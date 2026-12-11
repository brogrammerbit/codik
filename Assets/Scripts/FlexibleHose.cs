using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using DG.Tweening;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FlexibleHose : MonoBehaviour
{
    [Header("Attachments")]
    [SerializeField] private Transform startPoint;
    [SerializeField] private Transform endPoint;

    [Header("Hose Settings")]
    [SerializeField, Min(0.001f)]
    private float radius = 0.004f;

    [SerializeField, Min(0f)]
    private float sag = 0.15f;

    [SerializeField, Min(0.01f)]
    private float bendLength = 0.35f;

    [Header("Length Settings")]
    [SerializeField, Min(0.1f)]
    private float maxLength = 2f;

    [Header("Return Settings")]
    [SerializeField, Min(0.1f)]
    private float returnDuration = 0.8f;

    [Header("Mesh Quality")]
    [SerializeField, Range(8, 64)]
    private int segments = 32;

    [SerializeField, Range(4, 16)]
    private int sides = 8;

    private Mesh _mesh;

    private Vector3[] _vertices;
    private Vector3[] _normals;
    private Vector2[] _uv;
    private int[] _triangles;

    private float[] _sin;
    private float[] _cos;

    private Vector3 _lastStart;
    private Vector3 _lastEnd;
    private Vector3 _lastStartDirection;
    private Vector3 _lastEndDirection;

    private Matrix4x4 _lastMatrix;
    private bool _dirty = true;

    private XRGrabInteractable _grabInteractable;
    private Transform _movableEnd;
    private Rigidbody _endRigidbody;

    private Vector3 _homePosition;
    private Quaternion _homeRotation;

    private Tween _returnTween;

    private bool _homeSaved;
    private bool _isReturning;
    private bool _previousDetectCollisions;

    private void Awake()
    {
        if (endPoint != null)
        {
            _grabInteractable = endPoint
                .GetComponentInParent<XRGrabInteractable>(true);

            if (_grabInteractable != null)
            {
                _movableEnd = _grabInteractable.transform;
                _endRigidbody =
                    _movableEnd.GetComponent<Rigidbody>();
            }
        }

        SaveHomePosition();
        CreateMesh();
    }

    private void OnEnable()
    {
        _dirty = true;
    }

    private void LateUpdate()
    {
        if (startPoint == null || endPoint == null)
            return;

        LimitHoseLength();

        Vector3 start = startPoint.position;
        Vector3 end = endPoint.position;

        Vector3 startDirection = startPoint.forward;
        Vector3 endDirection = endPoint.forward;

        Matrix4x4 matrix = transform.localToWorldMatrix;

        if (!_dirty &&
            start == _lastStart &&
            end == _lastEnd &&
            startDirection == _lastStartDirection &&
            endDirection == _lastEndDirection &&
            matrix == _lastMatrix)
            return;

        _dirty = false;

        _lastStart = start;
        _lastEnd = end;
        _lastStartDirection = startDirection;
        _lastEndDirection = endDirection;
        _lastMatrix = matrix;

        UpdateMesh(start, end);
    }

    public void SaveHomePosition()
    {
        if (_movableEnd == null || startPoint == null)
            return;

        _homePosition = startPoint.InverseTransformPoint(
            _movableEnd.position);

        _homeRotation =
            Quaternion.Inverse(startPoint.rotation) *
            _movableEnd.rotation;

        _homeSaved = true;
    }

    private void LimitHoseLength()
    {
        if (_isReturning ||
            !_homeSaved ||
            _grabInteractable == null ||
            !_grabInteractable.isSelected)
            return;

        Vector3 offset =
            endPoint.position - startPoint.position;

        if (offset.sqrMagnitude <= maxLength * maxLength)
            return;

        ReturnToHome();
    }

    private void ReturnToHome()
    {
        if (_isReturning || _movableEnd == null)
            return;

        var manager = _grabInteractable.interactionManager;

        if (manager == null)
            return;

        _isReturning = true;

        for (int i = _grabInteractable.interactorsSelecting.Count - 1;
             i >= 0; i--)
        {
            manager.SelectExit(
                _grabInteractable.interactorsSelecting[i],
                _grabInteractable);
        }

        if (_grabInteractable.isSelected)
        {
            _isReturning = false;
            return;
        }

        _grabInteractable.enabled = false;

        if (_endRigidbody != null)
        {
            _previousDetectCollisions =
                _endRigidbody.detectCollisions;

            if (!_endRigidbody.isKinematic)
            {
                _endRigidbody.velocity = Vector3.zero;
                _endRigidbody.angularVelocity = Vector3.zero;
            }

            _endRigidbody.isKinematic = true;
            _endRigidbody.detectCollisions = false;
        }

        Vector3 initialPosition =
            startPoint.InverseTransformPoint(
                _movableEnd.position);

        Quaternion initialRotation =
            Quaternion.Inverse(startPoint.rotation) *
            _movableEnd.rotation;

        float progress = 0f;

        _returnTween = DOTween.To(
            () => progress,
            value =>
            {
                progress = value;

                Vector3 position = Vector3.Lerp(
                    initialPosition,
                    _homePosition,
                    value);

                Quaternion rotation = Quaternion.Slerp(
                    initialRotation,
                    _homeRotation,
                    value);

                _movableEnd.SetPositionAndRotation(
                    startPoint.TransformPoint(position),
                    startPoint.rotation * rotation);
            },
            1f,
            returnDuration
        )
        .SetEase(Ease.InOutSine)
        .SetLink(gameObject)
        .OnComplete(FinishReturn)
        .OnKill(FinishReturn);
    }

    private void FinishReturn()
    {
        if (!_isReturning)
            return;

        _returnTween = null;
        _isReturning = false;

        if (_endRigidbody != null)
        {
            _endRigidbody.isKinematic = true;

            _endRigidbody.detectCollisions =
                _previousDetectCollisions;
        }

        Physics.SyncTransforms();

        if (_grabInteractable != null)
            _grabInteractable.enabled = true;

        _dirty = true;
    }

    private void CreateMesh()
    {
        int ringSize = sides + 1;
        int vertexCount = (segments + 1) * ringSize;

        _vertices = new Vector3[vertexCount];
        _normals = new Vector3[vertexCount];
        _uv = new Vector2[vertexCount];

        _triangles = new int[segments * sides * 6];

        _sin = new float[ringSize];
        _cos = new float[ringSize];

        for (int j = 0; j < ringSize; j++)
        {
            float angle = j * Mathf.PI * 2f / sides;

            _sin[j] = Mathf.Sin(angle);
            _cos[j] = Mathf.Cos(angle);
        }

        for (int i = 0; i <= segments; i++)
        {
            for (int j = 0; j < ringSize; j++)
            {
                _uv[i * ringSize + j] = new Vector2(
                    (float)j / sides,
                    (float)i / segments);
            }
        }

        int index = 0;

        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < sides; j++)
            {
                int a = i * ringSize + j;
                int b = a + ringSize;

                _triangles[index++] = a;
                _triangles[index++] = a + 1;
                _triangles[index++] = b;

                _triangles[index++] = a + 1;
                _triangles[index++] = b + 1;
                _triangles[index++] = b;
            }
        }

        _mesh = new Mesh
        {
            name = "Flexible Hose Mesh"
        };

        _mesh.MarkDynamic();

        _mesh.vertices = _vertices;
        _mesh.normals = _normals;
        _mesh.uv = _uv;
        _mesh.triangles = _triangles;

        GetComponent<MeshFilter>().sharedMesh = _mesh;
    }

    private void UpdateMesh(Vector3 start, Vector3 end)
    {
        float distance = Vector3.Distance(start, end);

        float tension = Mathf.Clamp01(
            distance / maxLength);

        float slack = 1f - tension * tension;

        float currentSag =
            sag * Mathf.Sqrt(Mathf.Max(0f, slack));

        float currentBend = bendLength * slack;

        float bend = Mathf.Min(
            currentBend,
            Mathf.Max(distance * 0.5f, 0.01f));

        Vector3 p0 = start;

        Vector3 p1 =
            start + startPoint.forward * bend;

        Vector3 p2 =
            end + endPoint.forward * bend;

        Vector3 p3 = end;

        Vector3 right = Vector3.zero;

        int ringSize = sides + 1;

        Matrix4x4 worldToLocal =
            transform.worldToLocalMatrix;

        Matrix4x4 normalMatrix =
            transform.localToWorldMatrix.transpose;

        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float u = 1f - t;

            Vector3 position =
                u * u * u * p0 +
                3f * u * u * t * p1 +
                3f * u * t * t * p2 +
                t * t * t * p3;

            float sagFactor = 16f * t * t * u * u;

            position +=
                Vector3.down * currentSag * sagFactor;

            Vector3 tangent =
                3f * u * u * (p1 - p0) +
                6f * u * t * (p2 - p1) +
                3f * t * t * (p3 - p2);

            tangent += Vector3.down * currentSag *
                (32f * t * u * (1f - 2f * t));

            if (tangent.sqrMagnitude < 0.000001f)
                tangent = end - start;

            if (tangent.sqrMagnitude < 0.000001f)
                tangent = startPoint.forward;

            tangent.Normalize();

            right = Vector3.ProjectOnPlane(
                right, tangent);

            if (right.sqrMagnitude < 0.000001f)
            {
                Vector3 reference =
                    Mathf.Abs(Vector3.Dot(
                        tangent, Vector3.up)) > 0.95f
                        ? Vector3.right
                        : Vector3.up;

                right = Vector3.Cross(
                    reference, tangent);
            }

            right.Normalize();

            Vector3 up =
                Vector3.Cross(tangent, right).normalized;

            for (int j = 0; j < ringSize; j++)
            {
                Vector3 normal =
                    right * _cos[j] +
                    up * _sin[j];

                int index = i * ringSize + j;

                _vertices[index] =
                    worldToLocal.MultiplyPoint3x4(
                        position + normal * radius);

                _normals[index] =
                    normalMatrix.MultiplyVector(normal)
                        .normalized;
            }
        }

        _mesh.vertices = _vertices;
        _mesh.normals = _normals;

        _mesh.RecalculateBounds();
    }

    private void OnDisable()
    {
        _returnTween?.Kill(false);
        _returnTween = null;
    }

    private void OnDestroy()
    {
        _returnTween?.Kill(false);

        if (_mesh != null)
            Destroy(_mesh);
    }
}