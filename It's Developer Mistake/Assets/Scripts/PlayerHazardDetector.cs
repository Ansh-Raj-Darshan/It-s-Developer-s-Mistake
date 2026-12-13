
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class PlayerHazardDetector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameplayManager gameplayManager;
    [SerializeField] private GravityPlayerController player;

    [Header("Death Layers")]
    [SerializeField] private LayerMask spikeLayers;
    [SerializeField] private LayerMask laserLayers;

    [Header("Void Detection")]
    [SerializeField] private LayerMask voidGroundLayers = ~0;
    [SerializeField] private float voidCheckDistance = 12f;
    [SerializeField] private float minimumFallSpeed = 2f;
    [SerializeField] private float fallConfirmTime = 2f;
    [SerializeField, Range(0.1f, 1f)] private float groundProbeRadiusMultiplier = 0.75f;
    [SerializeField, Range(0f, 1f)] private float minimumGroundNormal = 0.45f;

    private readonly RaycastHit[] _groundHits = new RaycastHit[16];

    private Rigidbody _rb;
    private CapsuleCollider _capsule;
    private float _fallTimer;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();

        if (player == null)
            player = GetComponent<GravityPlayerController>();

        if (player == null || gameplayManager == null)
        {
            Debug.LogError(
                "PlayerHazardDetector: Assign GameplayManager and GravityPlayerController.",
                this
            );

            enabled = false;
        }
    }

    private void FixedUpdate()
    {
        if (gameplayManager.IsRespawning || player.IsSwitching)
        {
            ResetFallTimer();
            return;
        }

        Vector3 gravityDirection = -player.GravityUp.normalized;

        float fallSpeed = Vector3.Dot(
            _rb.linearVelocity,
            gravityDirection
        );

        if (fallSpeed < minimumFallSpeed)
        {
            ResetFallTimer();
            return;
        }

        if (HasGroundWithinRange(gravityDirection))
        {
            ResetFallTimer();
            return;
        }

        _fallTimer += Time.fixedDeltaTime;

        if (_fallTimer >= fallConfirmTime)
        {
            ResetFallTimer();
            gameplayManager.RespawnFromVoid();
        }
    }

    private bool HasGroundWithinRange(Vector3 gravityDirection)
    {
        Vector3 up = -gravityDirection;
        Vector3 scale = transform.lossyScale;

        float radius = _capsule.radius * Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.z)
        );

        float height = Mathf.Max(
            _capsule.height * Mathf.Abs(scale.y),
            radius * 2f
        );

        Vector3 center = transform.TransformPoint(_capsule.center);

        Vector3 origin = center +
            gravityDirection * (height * 0.5f - radius * 0.5f);

        float probeRadius = radius * groundProbeRadiusMultiplier;

        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            probeRadius,
            gravityDirection,
            _groundHits,
            voidCheckDistance,
            voidGroundLayers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = _groundHits[i].collider;

            if (hitCollider == null ||
                hitCollider.transform == transform ||
                hitCollider.transform.IsChildOf(transform))
                continue;

            if (Vector3.Dot(_groundHits[i].normal, up) <
                minimumGroundNormal)
                continue;

            return true;
        }

        return false;
    }

    private void ResetFallTimer()
    {
        _fallTimer = 0f;
    }

    private void OnTriggerEnter(Collider other)
    {
        HandleContact(other);
    }

    private void OnTriggerStay(Collider other)
    {
        HandleContact(other);
    }

    private void OnCollisionEnter(Collision collision)
    {
        HandleContact(collision.collider);
    }

    private void HandleContact(Collider other)
    {
        if (gameplayManager.IsRespawning || other == null)
            return;

        // Spikes take priority if an object accidentally has both layers.
        if (MatchesLayerInHierarchy(other.transform, spikeLayers))
        {
            ResetFallTimer();
            gameplayManager.RespawnFromSpike();
            return;
        }

        if (MatchesLayerInHierarchy(other.transform, laserLayers))
        {
            ResetFallTimer();
            gameplayManager.RespawnFromLaser();
            return;
        }

        gameplayManager.TrySetCheckpoint(other);
    }

    private static bool MatchesLayerInHierarchy(
        Transform target,
        LayerMask mask)
    {
        while (target != null)
        {
            if ((mask.value & (1 << target.gameObject.layer)) != 0)
                return true;

            target = target.parent;
        }

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        CapsuleCollider capsule = _capsule != null
            ? _capsule
            : GetComponent<CapsuleCollider>();

        if (capsule == null)
            return;

        Vector3 gravityDirection = player != null
            ? -player.GravityUp.normalized
            : Vector3.down;

        Vector3 scale = transform.lossyScale;

        float radius = capsule.radius * Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.z)
        );

        float height = Mathf.Max(
            capsule.height * Mathf.Abs(scale.y),
            radius * 2f
        );

        Vector3 center = transform.TransformPoint(capsule.center);

        Vector3 origin = center +
            gravityDirection * (height * 0.5f - radius * 0.5f);

        float probeRadius = radius * groundProbeRadiusMultiplier;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(origin, probeRadius);

        Gizmos.DrawLine(
            origin,
            origin + gravityDirection * voidCheckDistance
        );

        Gizmos.DrawWireSphere(
            origin + gravityDirection * voidCheckDistance,
            probeRadius
        );
    }
}
