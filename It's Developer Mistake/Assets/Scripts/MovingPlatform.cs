
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class MovingPlatform : MonoBehaviour
{
    private enum MovementAxis
    {
        X,
        Y,
        Z
    }

    private struct Rider
    {
        public Rigidbody Body;
        public GravityPlayerController Controller;

        public Rider(Rigidbody body, GravityPlayerController controller)
        {
            Body = body;
            Controller = controller;
        }
    }

    [Header("Movement")]
    [SerializeField] private MovementAxis axis = MovementAxis.Y;
    [SerializeField] private Transform startPoint;
    [SerializeField] private Transform endPoint;
    [SerializeField] private float speed = 2f;
    [SerializeField] private float waitAtEnds = 0.5f;

    [Header("Player Carry")]
    [SerializeField, Range(0f, 1f)] private float supportNormalThreshold = 0.65f;

    [Header("Gizmos")]
    [SerializeField] private float gizmoRadius = 0.2f;

    private readonly List<Rider> _riders = new();
    private readonly ContactPoint[] _contacts = new ContactPoint[8];

    private Rigidbody _rb;

    private Vector3 _startPosition;
    private Vector3 _endPosition;

    private bool _movingToEnd = true;
    private float _waitTimer;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();

        if (startPoint == null || endPoint == null)
        {
            Debug.LogError("MovingPlatform: Assign Start Point and End Point.", this);
            enabled = false;
            return;
        }

        _rb.isKinematic = true;
        _rb.useGravity = false;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;

        Vector3 basePosition = _rb.position;

        _startPosition = GetAxisPosition(basePosition, startPoint.position);
        _endPosition = GetAxisPosition(basePosition, endPoint.position);

        if (Vector3.Distance(_startPosition, _endPosition) < 0.01f)
        {
            Debug.LogWarning("MovingPlatform: Start and End positions are too close.", this);
            enabled = false;
        }
    }

    private void Start()
    {
        _rb.position = _startPosition;
        _waitTimer = waitAtEnds;
        Physics.SyncTransforms();
    }

    private void FixedUpdate()
    {
        if (_waitTimer > 0f)
        {
            _waitTimer -= Time.fixedDeltaTime;
            return;
        }

        Vector3 target = _movingToEnd
            ? _endPosition
            : _startPosition;

        Vector3 nextPosition = Vector3.MoveTowards(
            _rb.position,
            target,
            speed * Time.fixedDeltaTime
        );

        Vector3 platformDelta = nextPosition - _rb.position;

        _rb.MovePosition(nextPosition);

        if (platformDelta.sqrMagnitude > 0f)
            CarryRiders(platformDelta);

        if ((nextPosition - target).sqrMagnitude < 0.0001f)
        {
            _movingToEnd = !_movingToEnd;
            _waitTimer = waitAtEnds;
        }
    }

    private void CarryRiders(Vector3 platformDelta)
    {
        for (int i = _riders.Count - 1; i >= 0; i--)
        {
            Rider rider = _riders[i];

            if (rider.Body == null || rider.Controller == null)
            {
                _riders.RemoveAt(i);
                continue;
            }

            if (!rider.Controller.IsGrounded ||
                rider.Controller.IsSwitching ||
                rider.Body.isKinematic)
                continue;

            rider.Body.position += platformDelta;
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        Rigidbody body = collision.rigidbody;

        if (body == null || body == _rb || body.isKinematic)
            return;

        GravityPlayerController controller =
            body.GetComponent<GravityPlayerController>();

        if (controller == null)
            return;

        int contactCount = collision.GetContacts(_contacts);

        Vector3 gravityUp = controller.GravityUp;

        for (int i = 0; i < contactCount; i++)
        {
            float supportDot = Mathf.Abs(
                Vector3.Dot(_contacts[i].normal, gravityUp)
            );

            if (supportDot < supportNormalThreshold)
                continue;

            AddRider(body, controller);
            return;
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        Rigidbody body = collision.rigidbody;

        if (body == null)
            return;

        RemoveRider(body);
    }

    private void AddRider(
        Rigidbody body,
        GravityPlayerController controller)
    {
        for (int i = 0; i < _riders.Count; i++)
        {
            if (_riders[i].Body == body)
                return;
        }

        _riders.Add(new Rider(body, controller));
    }

    private void RemoveRider(Rigidbody body)
    {
        for (int i = _riders.Count - 1; i >= 0; i--)
        {
            if (_riders[i].Body == body)
                _riders.RemoveAt(i);
        }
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
        if (startPoint == null || endPoint == null)
            return;

        Vector3 basePosition = transform.position;

        Vector3 start = GetAxisPosition(basePosition, startPoint.position);
        Vector3 end = GetAxisPosition(basePosition, endPoint.position);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(start, gizmoRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(end, gizmoRadius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(start, end);
    }
}
