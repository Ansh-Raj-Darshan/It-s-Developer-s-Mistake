
using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class PlayerStepClimber : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GravityPlayerController player;
    [SerializeField] private LayerMask stepMask = ~0;

    [Header("Step Settings")]
    [SerializeField] private float maxStepHeight = 0.35f;
    [SerializeField] private float minStepHeight = 0.03f;
    [SerializeField] private float forwardProbeDistance = 0.15f;
    [SerializeField] private float topProbeOffset = 0.06f;
    [SerializeField] private float topProbeHeight = 0.12f;
    [SerializeField] private float stepOffset = 0.02f;

    private Rigidbody _rb;
    private CapsuleCollider _capsule;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();

        if (player == null)
        {
            Debug.LogError("Gravity Player reference is missing.", this);
            enabled = false;
            return;
        }

        if (_capsule.direction != 1)
        {
            Debug.LogError("Player CapsuleCollider must use Y direction.", this);
            enabled = false;
        }
    }

    private void FixedUpdate()
    {
        if (!player.IsGrounded)
            return;

        Vector3 up = player.GravityUp.normalized;

        if (Vector3.Dot(transform.up, up) < 0.95f)
            return;

        Vector3 direction = Vector3.ProjectOnPlane(
            player.MoveDirection,
            up
        ).normalized;

        if (direction.sqrMagnitude < 0.01f)
            return;

        TryStepUp(direction, up);
    }

    private void TryStepUp(Vector3 direction, Vector3 up)
    {
        Vector3 scale = transform.lossyScale;

        float radius = _capsule.radius *
            Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));

        float height = Mathf.Max(
            _capsule.height * Mathf.Abs(scale.y),
            radius * 2f
        );

        Vector3 center = transform.TransformPoint(_capsule.center);
        Vector3 bottom = center - up * (height * 0.5f);

        Vector3 lowerOrigin = bottom + up * minStepHeight;
        float probeDistance = radius + forwardProbeDistance;

        if (!Physics.Raycast(
            lowerOrigin,
            direction,
            out RaycastHit obstacle,
            probeDistance,
            stepMask,
            QueryTriggerInteraction.Ignore))
            return;

        if (Vector3.Dot(obstacle.normal, up) > 0.35f)
            return;

        Vector3 upperOrigin = bottom +
            up * (maxStepHeight + minStepHeight + 0.05f);

        if (Physics.Raycast(
            upperOrigin,
            direction,
            probeDistance,
            stepMask,
            QueryTriggerInteraction.Ignore))
            return;

        Vector3 topOrigin = lowerOrigin +
            direction * (obstacle.distance + topProbeOffset) +
            up * (maxStepHeight + topProbeHeight);

        float downDistance =
            maxStepHeight + topProbeHeight + minStepHeight;

        if (!Physics.Raycast(
            topOrigin,
            -up,
            out RaycastHit stepTop,
            downDistance,
            stepMask,
            QueryTriggerInteraction.Ignore))
            return;

        if (Vector3.Dot(stepTop.normal, up) < 0.65f)
            return;

        float stepRise = Vector3.Dot(
            stepTop.point - bottom,
            up
        );

        if (stepRise < minStepHeight || stepRise > maxStepHeight)
            return;

        Vector3 velocity = _rb.linearVelocity;
        float verticalSpeed = Vector3.Dot(velocity, up);

        if (verticalSpeed > 0.25f)
            return;

        _rb.position += up * (stepRise + stepOffset);

        if (verticalSpeed < 0f)
        {
            _rb.linearVelocity -= up * verticalSpeed;
        }
    }
}
