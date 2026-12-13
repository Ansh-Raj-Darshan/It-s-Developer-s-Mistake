
using System.Collections;
using UnityEngine;

public sealed class LaserBeamController : MonoBehaviour
{
    private enum LaserMode
    {
        Twinkle,
        Movable
    }

    private enum MovementAxis
    {
        X,
        Y,
        Z
    }

    [Header("Mode")]
    [SerializeField] private LaserMode mode = LaserMode.Twinkle;

    [Header("Laser Object")]
    [Tooltip("Only this object is enabled or disabled. Keep this script on its parent.")]
    [SerializeField] private GameObject laserBeamObject;

    [Header("Twinkle Settings")]
    [SerializeField] private bool startActive = true;
    [SerializeField] private float activeDuration = 2f;
    [SerializeField] private float inactiveDuration = 2f;

    [Header("Movable Settings")]
    [SerializeField] private MovementAxis axis = MovementAxis.Y;
    [SerializeField] private Transform startPoint;
    [SerializeField] private Transform endPoint;
    [SerializeField] private float speed = 2f;
    [SerializeField] private float waitAtEnds = 0.5f;

    [Header("Gizmos")]
    [SerializeField] private float gizmoRadius = 0.2f;

    private Transform _beamTransform;
    private Rigidbody _beamRigidbody;

    private Vector3 _startPosition;
    private Vector3 _endPosition;

    private bool _movingToEnd = true;
    private float _waitTimer;

    private Coroutine _twinkleRoutine;

    private void Awake()
    {
        if (laserBeamObject == null)
        {
            Debug.LogError("LaserBeamController: Assign Laser Beam Object.", this);
            enabled = false;
            return;
        }

        _beamTransform = laserBeamObject.transform;
        _beamRigidbody = laserBeamObject.GetComponent<Rigidbody>();

        if (mode == LaserMode.Movable)
        {
            if (startPoint == null || endPoint == null)
            {
                Debug.LogError("LaserBeamController: Assign Start and End Points.", this);
                enabled = false;
                return;
            }

            Vector3 basePosition = _beamTransform.position;

            _startPosition = GetAxisPosition(basePosition, startPoint.position);
            _endPosition = GetAxisPosition(basePosition, endPoint.position);

            if (Vector3.Distance(_startPosition, _endPosition) < 0.01f)
            {
                Debug.LogWarning("Laser movement points are too close.", this);
                enabled = false;
                return;
            }

            if (_beamRigidbody != null)
            {
                _beamRigidbody.isKinematic = true;
                _beamRigidbody.useGravity = false;
                _beamRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            }
        }
    }

    private void Start()
    {
        if (mode == LaserMode.Twinkle)
        {
            _twinkleRoutine = StartCoroutine(TwinkleRoutine());
            return;
        }

        laserBeamObject.SetActive(true);

        SetBeamPosition(_startPosition);
        _waitTimer = waitAtEnds;

        Physics.SyncTransforms();
    }

    private IEnumerator TwinkleRoutine()
    {
        laserBeamObject.SetActive(startActive);

        while (true)
        {
            yield return new WaitForSeconds(
                Mathf.Max(0.01f, startActive ? activeDuration : inactiveDuration)
            );

            startActive = !startActive;
            laserBeamObject.SetActive(startActive);

            // Each cycle uses the duration belonging to the new state.
        }
    }

    private void FixedUpdate()
    {
        if (mode != LaserMode.Movable)
            return;

        if (_waitTimer > 0f)
        {
            _waitTimer -= Time.fixedDeltaTime;
            return;
        }

        Vector3 target = _movingToEnd
            ? _endPosition
            : _startPosition;

        Vector3 nextPosition = Vector3.MoveTowards(
            _beamTransform.position,
            target,
            speed * Time.fixedDeltaTime
        );

        SetBeamPosition(nextPosition);

        if ((nextPosition - target).sqrMagnitude < 0.0001f)
        {
            _movingToEnd = !_movingToEnd;
            _waitTimer = waitAtEnds;
        }
    }

    private void SetBeamPosition(Vector3 position)
    {
        if (_beamRigidbody != null)
            _beamRigidbody.MovePosition(position);
        else
            _beamTransform.position = position;
    }

    private Vector3 GetAxisPosition(Vector3 basePosition, Vector3 point)
    {
        switch (axis)
        {
            case MovementAxis.X:
                basePosition.x = point.x;
                break;

            case MovementAxis.Y:
                basePosition.y = point.y;
                break;

            case MovementAxis.Z:
                basePosition.z = point.z;
                break;
        }

        return basePosition;
    }

    private void OnDrawGizmosSelected()
    {
        if (mode != LaserMode.Movable ||
            startPoint == null ||
            endPoint == null ||
            laserBeamObject == null)
            return;

        Vector3 basePosition = laserBeamObject.transform.position;

        Vector3 start = GetAxisPosition(basePosition, startPoint.position);
        Vector3 end = GetAxisPosition(basePosition, endPoint.position);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(start, gizmoRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(end, gizmoRadius);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(start, end);
    }

    private void OnDisable()
    {
        if (_twinkleRoutine != null)
        {
            StopCoroutine(_twinkleRoutine);
            _twinkleRoutine = null;
        }
    }
}
