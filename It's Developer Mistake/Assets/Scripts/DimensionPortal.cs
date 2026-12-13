
using System.Collections;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class DimensionPortal : MonoBehaviour
{
    private enum Dimension
    {
        First,
        Mirror
    }

    [Header("References")]
    [SerializeField] private GravityPlayerController playerController;

    [Header("Portal")]
    [SerializeField] private Transform portalRoot;
    [SerializeField] private Transform portalCenter;

    [Header("Player Detection")]
    [SerializeField] private LayerMask playerLayers;
    [SerializeField, Min(0.1f)] private float detectionRadius = 2.5f;

    [Header("Dimension Setup")]
    [SerializeField] private Dimension startingDimension;
    [SerializeField] private GameObject firstDimensionRoot;
    [SerializeField] private GameObject mirrorDimensionRoot;
    [SerializeField] private Material firstDimensionSkybox;
    [SerializeField] private Material mirrorDimensionSkybox;

    [Header("Player Load Points")]
    [SerializeField] private Transform firstDimensionLoadPoint;
    [SerializeField] private Transform mirrorDimensionLoadPoint;

    [Header("Loading Screen")]
    [SerializeField] private CanvasGroup loadingGroup;
    [SerializeField] private TMP_Text loadingText;
    [SerializeField] private string firstDimensionMessage = "Loading First Dimension...";
    [SerializeField] private string mirrorDimensionMessage = "Loading Mirror Dimension...";
    [SerializeField] private float fadeDuration = 0.35f;
    [SerializeField] private float loadingDelay = 1f;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = true;
    [SerializeField] private bool showGizmos = true;

    private Rigidbody _rb;
    private readonly Collider[] _detectedPlayers = new Collider[16];

    private Vector3 _firstLoadPosition;
    private Quaternion _firstLoadRotation;
    private Vector3 _mirrorLoadPosition;
    private Quaternion _mirrorLoadRotation;

    private bool _isMirrorDimension;
    private bool _isTransitioning;
    private bool _playerInside;

    public bool IsMirrorDimension => _isMirrorDimension;
    public bool StartingDimensionIsMirror => startingDimension == Dimension.Mirror;
    public bool IsTransitioning => _isTransitioning;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();

        if (playerController == null)
            playerController = GetComponent<GravityPlayerController>();

        if (playerController == null ||
          portalRoot == null ||
            portalCenter == null ||
           firstDimensionRoot == null ||
            mirrorDimensionRoot == null ||
         firstDimensionLoadPoint == null ||
            mirrorDimensionLoadPoint == null)
        {
            Debug.LogError("DimensionPortal: Missing references.", this);
            enabled = false;
         return;
        }

        if (firstDimensionRoot == mirrorDimensionRoot ||
         portalRoot == transform)
        {
            Debug.LogError(
                "DimensionPortal: Invalid dimension roots or Portal Root reference.",
                this
            );
            enabled = false;
            return;
        }

        if (transform.IsChildOf(firstDimensionRoot.transform) ||
            transform.IsChildOf(mirrorDimensionRoot.transform))
        {
            Debug.LogError(
                "DimensionPortal: Player must stay outside both dimension roots.",
                this
            );
            enabled = false;
            return;
        }

        _firstLoadPosition = firstDimensionLoadPoint.position;
        _firstLoadRotation = firstDimensionLoadPoint.rotation;

        _mirrorLoadPosition = mirrorDimensionLoadPoint.position;
        _mirrorLoadRotation = mirrorDimensionLoadPoint.rotation;

        KeepPortalPersistent();

        if (loadingGroup != null)
        {
            loadingGroup.alpha = 0f;
          loadingGroup.interactable = false;
            loadingGroup.blocksRaycasts = false;
            loadingGroup.gameObject.SetActive(false);
        }

        SetDimensionInstant(StartingDimensionIsMirror);
    }

    private void KeepPortalPersistent()
    {
        bool portalInsideDimension =
            portalRoot.IsChildOf(firstDimensionRoot.transform) ||
            portalRoot.IsChildOf(mirrorDimensionRoot.transform);

        bool portalAttachedToPlayer =
            portalRoot.IsChildOf(transform);

        if (portalInsideDimension || portalAttachedToPlayer)
            portalRoot.SetParent(null, true);

        if (portalCenter != portalRoot &&
            !portalCenter.IsChildOf(portalRoot))
        {
            bool centerInsideDimension =
                portalCenter.IsChildOf(firstDimensionRoot.transform) ||
                portalCenter.IsChildOf(mirrorDimensionRoot.transform);

            bool centerAttachedToPlayer =
                portalCenter.IsChildOf(transform);

            if (centerInsideDimension || centerAttachedToPlayer)
                portalCenter.SetParent(null, true);
        }
    }

    private void Update()
    {
        if (_isTransitioning || !playerController.enabled)
            return;
    if (playerController.PortalEnter || playerController.IsSwitching)
            return;
        int count = Physics.OverlapSphereNonAlloc(
            portalCenter.position,
            detectionRadius,
     _detectedPlayers,
            playerLayers,
            QueryTriggerInteraction.Collide
        );

        bool foundPlayer = false;

        for (int i = 0; i < count; i++)
        {
        Collider detected = _detectedPlayers[i];

            if (detected == null)
                continue;
            if (detected.attachedRigidbody == _rb ||
                detected.GetComponentInParent<GravityPlayerController>() == playerController)
            {
                foundPlayer = true;
                break;
            }
        }

        if (foundPlayer && !_playerInside)
        {
            _playerInside = true;

            if (showDebugLogs)
            Debug.Log("Portal detected player!", this);

            StartCoroutine(SwitchDimension(!_isMirrorDimension));
        }

        if (!foundPlayer)
            _playerInside = false;
        for (int i = 0; i < count; i++)
            _detectedPlayers[i] = null;
    }

    private IEnumerator SwitchDimension(bool targetMirror)
    {
        _isTransitioning = true;

        playerController.SetPortalEnter(true);
        playerController.enabled = false;

        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
        _rb.isKinematic = true;

        if (loadingGroup != null)
        {
          loadingGroup.gameObject.SetActive(true);
            loadingGroup.alpha = 0f;
        }

        if (loadingText != null)
        {
            loadingText.text = targetMirror
                ? mirrorDimensionMessage
               : firstDimensionMessage;
        }

        yield return FadeLoading(1f);

        if (loadingDelay > 0f)
            yield return new WaitForSecondsRealtime(loadingDelay);

        Vector3 destinationPosition = targetMirror
            ? _mirrorLoadPosition
      : _firstLoadPosition;

        Quaternion destinationRotation = targetMirror
            ? _mirrorLoadRotation
        : _firstLoadRotation;

        SetDimensionInstant(targetMirror);

        bool invertedGravity =
            Vector3.Dot(destinationRotation * Vector3.up, Vector3.up) < 0f;

        transform.SetPositionAndRotation(
            destinationPosition,
            destinationRotation
        );

        _rb.position = destinationPosition;
     _rb.rotation = destinationRotation;

     playerController.RestoreGravityState(invertedGravity);
        playerController.SetInvertControls(targetMirror);

        Physics.SyncTransforms();

        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
        _rb.isKinematic = false;

        playerController.enabled = true;

        yield return new WaitForFixedUpdate();
        yield return FadeLoading(0f);

        if (loadingGroup != null)
            loadingGroup.gameObject.SetActive(false);

        playerController.SetPortalEnter(false);

        _playerInside = true;
        _isTransitioning = false;

        if (showDebugLogs)
        {
            Debug.Log(
                "Dimension changed to: " +
                (targetMirror ? "Mirror" : "First"),
                this
            );
        }
    }

    public void SetDimensionInstant(bool mirror)
    {
        _isMirrorDimension = mirror;
        firstDimensionRoot.SetActive(!mirror);
        mirrorDimensionRoot.SetActive(mirror);

        Material skybox = mirror
            ? mirrorDimensionSkybox
          : firstDimensionSkybox;

        if (skybox != null)
        {
            RenderSettings.skybox = skybox;
            DynamicGI.UpdateEnvironment();
        }

        playerController.SetInvertControls(mirror);
    }

    private IEnumerator FadeLoading(float target)
    {
        if (loadingGroup == null)
            yield break;

        if (fadeDuration <= 0f)
        {
            loadingGroup.alpha = target;
            yield break;
        }

        float start = loadingGroup.alpha;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            loadingGroup.alpha = Mathf.Lerp(
            start,
              target,
                Mathf.Clamp01(elapsed / fadeDuration)
            );

            yield return null;
        }

        loadingGroup.alpha = target;
    }

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos || portalCenter == null)
            return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(
            portalCenter.position,
            detectionRadius
        );
    }
}
