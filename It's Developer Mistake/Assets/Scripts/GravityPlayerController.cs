
using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class GravityPlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintSpeed = 8.5f;
    [SerializeField] private float groundAcceleration = 28f;
    [SerializeField] private float airAcceleration = 9f;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 6f;
    [SerializeField] private float sprintJumpForwardBoost = 3.5f;
    [SerializeField] private float jumpBufferTime = 0.15f;
    [SerializeField] private float coyoteTime = 0.12f;

    [Header("Gravity")]
    [SerializeField] private float gravityStrength = 25f;
    [SerializeField] private float groundCheckDistance = 0.18f;

    [Header("Gravity Switch")]
    [SerializeField] private float gravitySwitchDuration = 0.25f;

    [Header("Dimension Controls")]
    [SerializeField] private bool invertControls;

    [Header("Camera Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private Vector2 pitchLimits = new(-85f, 85f);
    [SerializeField] private bool lockCursorOnStart = true;

    private Rigidbody _rb;
    private CapsuleCollider _capsule;

    private Vector2 _moveInput;
    private float _pitch;
    private float _pendingYaw;

    private bool _isGrounded;
    private bool _hasGroundingState;
    private bool _isInverted;
    private bool _isSwitching;
    private bool _isSprinting;
    private bool _portalEnter;

    private float _jumpBufferCounter;
    private float _coyoteCounter;
    private float _switchTimer;

    private Quaternion _switchStartRotation;
    private Quaternion _switchTargetRotation;

    private Vector3 _moveDirection;
    private readonly RaycastHit[] _groundHits = new RaycastHit[8];

    public bool IsGrounded => _isGrounded;
    public bool IsSprinting => _isSprinting;
    public bool IsInverted => _isInverted;
    public bool IsSwitching => _isSwitching;
    public bool InvertControls => invertControls;
    public bool PortalEnter => _portalEnter;

    public float MovementAmount => _moveInput.magnitude;

    public Vector3 MoveDirection => _moveDirection;
    public Vector3 GravityUp => _isInverted ? Vector3.down : Vector3.up;

    public event Action Jumped;
    public event Action Landed;
    public event Action GravitySwitched;

    private void Awake()
    {
        if (cameraPivot == null)
        {
            Debug.LogError("Camera Pivot is missing!", this);
            enabled = false;
            return;
        }

        _rb = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();

        _rb.useGravity = false;
        _rb.constraints |= RigidbodyConstraints.FreezeRotation;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        _pitch = NormalizeAngle(cameraPivot.localEulerAngles.x);
    }

    private void Start()
    {
        if (lockCursorOnStart)
            LockCursor();
    }

    private void Update()
    {
        ReadMovementInput();
        HandleCursor();
        HandleLook();
        HandleActions();
    }

    private void FixedUpdate()
    {
        if (_isSwitching)
        {
            UpdateGravitySwitch();
            return;
        }

        ApplyYaw();

        Vector3 gravityUp = GravityUp;
        Vector3 gravityDirection = -gravityUp;

        UpdateGrounded(gravityDirection);

        if (!_isGrounded)
        {
            _coyoteCounter = Mathf.Max(
                0f,
                _coyoteCounter - Time.fixedDeltaTime
            );
        }

        UpdateMovement(gravityUp);
        ConsumeJump(gravityUp);

        _rb.AddForce(
            gravityDirection * gravityStrength,
            ForceMode.Acceleration
        );
    }

    private void ReadMovementInput()
    {
        if (_portalEnter)
        {
            _moveInput = Vector2.zero;
            _isSprinting = false;
            return;
        }

        Vector2 input = new Vector2(
            Input.GetAxisRaw("Horizontal"),
            Input.GetAxisRaw("Vertical")
        );

        // Mirror dimension reverses both movement axes.
        if (invertControls)
            input *= -1f;

        _moveInput = Vector2.ClampMagnitude(input, 1f);

        KeyCode sprintKey = invertControls
            ? KeyCode.Space
            : KeyCode.LeftShift;

        _isSprinting =
            Input.GetKey(sprintKey) &&
            _moveInput.y > 0.1f &&
            _moveInput.sqrMagnitude > 0.01f;
    }

    private void HandleCursor()
    {
        if (_portalEnter)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Input.GetMouseButtonDown(0) &&
                 Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }
    }

    private void HandleLook()
    {
        if (_portalEnter ||
            Cursor.lockState != CursorLockMode.Locked ||
            _isSwitching)
            return;

        float lookDirection = invertControls ? -1f : 1f;

        float mouseX = Input.GetAxisRaw("Mouse X") * lookDirection;
        float mouseY = Input.GetAxisRaw("Mouse Y") * lookDirection;

        _pendingYaw += mouseX * mouseSensitivity;

        _pitch -= mouseY * mouseSensitivity;
        _pitch = Mathf.Clamp(
            _pitch,
            pitchLimits.x,
            pitchLimits.y
        );

        cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    private void HandleActions()
    {
        if (_portalEnter)
            return;

        if (Input.GetKeyDown(KeyCode.Tab) && !_isSwitching)
            BeginGravitySwitch();

        KeyCode jumpKey = invertControls
            ? KeyCode.LeftShift
            : KeyCode.Space;

        if (Input.GetKeyDown(jumpKey))
        {
            _jumpBufferCounter = jumpBufferTime;
        }
        else
        {
            _jumpBufferCounter = Mathf.Max(
                0f,
                _jumpBufferCounter - Time.deltaTime
            );
        }
    }

    private void ApplyYaw()
    {
        if (Mathf.Abs(_pendingYaw) < 0.001f)
            return;

        Quaternion rotation = Quaternion.AngleAxis(
            _pendingYaw,
            GravityUp
        ) * _rb.rotation;

        _rb.MoveRotation(rotation);
        _pendingYaw = 0f;
    }

    private void BeginGravitySwitch()
    {
        _isInverted = !_isInverted;

        _switchStartRotation = _rb.rotation;

        Vector3 forward = _switchStartRotation * Vector3.forward;

        _switchTargetRotation =
            Quaternion.AngleAxis(180f, forward) *
            _switchStartRotation;

        _switchTimer = gravitySwitchDuration;
        _isSwitching = _switchTimer > 0f;

        _pendingYaw = 0f;
        _jumpBufferCounter = 0f;
        _coyoteCounter = 0f;
        _isGrounded = false;

        if (!_isSwitching)
            _rb.MoveRotation(_switchTargetRotation);

        GravitySwitched?.Invoke();
    }

    private void UpdateGravitySwitch()
    {
        _switchTimer -= Time.fixedDeltaTime;

        float progress = 1f - Mathf.Clamp01(
            _switchTimer / gravitySwitchDuration
        );

        float easedProgress = progress * progress * (3f - 2f * progress);

        Quaternion rotation = Quaternion.Slerp(
            _switchStartRotation,
            _switchTargetRotation,
            easedProgress
        );

        _rb.MoveRotation(rotation);
        _rb.linearVelocity = Vector3.zero;

        if (_switchTimer <= 0f)
        {
            _isSwitching = false;
            _rb.MoveRotation(_switchTargetRotation);
        }
    }

    private void UpdateGrounded(Vector3 gravityDirection)
    {
        Vector3 scale = transform.lossyScale;

        float radius = _capsule.radius * Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.z)
        ) * 0.9f;

        float height = Mathf.Max(
            _capsule.height * Mathf.Abs(scale.y),
            radius * 2f
        );

        Vector3 center = transform.TransformPoint(_capsule.center);

        Vector3 origin = center +
            gravityDirection * (height * 0.5f - radius);

        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            radius,
            gravityDirection,
            _groundHits,
            groundCheckDistance + 0.05f,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        bool wasGrounded = _isGrounded;
        _isGrounded = false;

        Vector3 gravityUp = -gravityDirection;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _groundHits[i];
            Collider hitCollider = hit.collider;

            if (hitCollider == null ||
                hitCollider.transform == transform ||
                hitCollider.transform.IsChildOf(transform))
                continue;

            if (Vector3.Dot(hit.normal, gravityUp) < 0.45f)
                continue;

            _isGrounded = true;
            break;
        }

        if (_isGrounded)
        {
            _coyoteCounter = coyoteTime;

            if (_hasGroundingState && !wasGrounded)
                Landed?.Invoke();
        }

        _hasGroundingState = true;
    }

    private void UpdateMovement(Vector3 gravityUp)
    {
        Vector3 forward = Vector3.ProjectOnPlane(
            cameraPivot.forward,
            gravityUp
        );

        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.ProjectOnPlane(
                transform.forward,
                gravityUp
            );

        forward.Normalize();

        Vector3 right = Vector3.ProjectOnPlane(
            cameraPivot.right,
            gravityUp
        );

        if (right.sqrMagnitude < 0.001f)
            right = Vector3.Cross(gravityUp, forward);

        right.Normalize();

        _moveDirection =
            forward * _moveInput.y +
            right * _moveInput.x;

        if (_moveDirection.sqrMagnitude > 1f)
            _moveDirection.Normalize();

        float speed = _isSprinting ? sprintSpeed : walkSpeed;

        Vector3 velocity = _rb.linearVelocity;

        Vector3 verticalVelocity = Vector3.Project(
            velocity,
            gravityUp
        );

        Vector3 planarVelocity = Vector3.ProjectOnPlane(
            velocity,
            gravityUp
        );

        if (_isGrounded &&
            Vector3.Dot(verticalVelocity, gravityUp) < 0f)
        {
            verticalVelocity = Vector3.zero;
        }

        Vector3 targetVelocity =
            _moveDirection * (speed * _moveInput.magnitude);

        float acceleration = _isGrounded
            ? groundAcceleration
            : airAcceleration;

        planarVelocity = Vector3.MoveTowards(
            planarVelocity,
            targetVelocity,
            acceleration * Time.fixedDeltaTime
        );

        _rb.linearVelocity = planarVelocity + verticalVelocity;
    }

    private void ConsumeJump(Vector3 gravityUp)
    {
        if (_jumpBufferCounter <= 0f || _coyoteCounter <= 0f)
            return;

        Vector3 forward = Vector3.ProjectOnPlane(
            cameraPivot.forward,
            gravityUp
        ).normalized;

        if (_moveDirection.sqrMagnitude > 0.01f)
            forward = _moveDirection.normalized;

        Vector3 planarVelocity = Vector3.ProjectOnPlane(
            _rb.linearVelocity,
            gravityUp
        );

        _rb.linearVelocity = planarVelocity + gravityUp * jumpForce;

        if (_isSprinting)
            _rb.linearVelocity += forward * sprintJumpForwardBoost;

        _isGrounded = false;
        _coyoteCounter = 0f;
        _jumpBufferCounter = 0f;

        Jumped?.Invoke();
    }

    public void SetInvertControls(bool inverted)
    {
        invertControls = inverted;
        _moveInput = Vector2.zero;
        _moveDirection = Vector3.zero;
        _isSprinting = false;
        _pendingYaw = 0f;
        _jumpBufferCounter = 0f;
    }

    public void SetPortalEnter(bool entering)
    {
        _portalEnter = entering;

        if (entering)
        {
            _moveInput = Vector2.zero;
            _moveDirection = Vector3.zero;
            _isSprinting = false;
            _jumpBufferCounter = 0f;
            _pendingYaw = 0f;
        }
    }

    public void RestoreGravityState(bool inverted)
    {
        _isInverted = inverted;
        _isSwitching = false;
        _switchTimer = 0f;

        _switchStartRotation = _rb.rotation;
        _switchTargetRotation = _rb.rotation;

        _moveInput = Vector2.zero;
        _moveDirection = Vector3.zero;
        _isSprinting = false;
        _pendingYaw = 0f;

        _jumpBufferCounter = 0f;
        _coyoteCounter = 0f;
        _isGrounded = false;
        _hasGroundingState = false;

        _pitch = NormalizeAngle(cameraPivot.localEulerAngles.x);
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private static float NormalizeAngle(float angle)
    {
        return angle > 180f ? angle - 360f : angle;
    }
}
