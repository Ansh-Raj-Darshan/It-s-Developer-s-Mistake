
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(AudioSource))]
public sealed class GameplayManager : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Transform player;
    [SerializeField] private Rigidbody playerRigidbody;
    [SerializeField] private GravityPlayerController playerController;
    [SerializeField] private DimensionPortal dimensionPortal;

    [Header("Initial Spawn")]
    [SerializeField] private bool initialSpawnInverted;

    [Header("Checkpoint Order")]
    [SerializeField] private Transform[] checkpointTriggers;
    [SerializeField] private LayerMask checkpointLayer;
    [SerializeField] private string saveID = "MainLevel";
    [SerializeField] private bool debugCheckpoints = true;

    [Header("Respawn UI")]
    [SerializeField] private CanvasGroup respawnGroup;
    [SerializeField] private TMP_Text respawnText;
    [SerializeField] private string voidMessage = "You enter the void...";
    [SerializeField] private string spikeMessage = "You hit by a spike...";
    [SerializeField] private string laserMessage = "You burn by laser...";
    [SerializeField] private float fadeInDuration = 0.35f;
    [SerializeField] private float respawnHoldDuration = 0.3f;
    [SerializeField] private float fadeOutDuration = 0.45f;

    [Header("Checkpoint Notification")]
    [SerializeField] private CanvasGroup checkpointGroup;
    [SerializeField] private TMP_Text checkpointText;
    [SerializeField] private string checkpointMessage = "Checkpoint Set";
    [SerializeField] private float notificationFadeDuration = 0.25f;
    [SerializeField] private float notificationDuration = 3f;

    [Header("Win Screen")]
    [SerializeField] private CanvasGroup winScreenGroup;
    [SerializeField] private GameObject creditsContent;
    [SerializeField, Min(0f)] private float winScreenDuration = 9f;

    [Header("Respawn Audio")]
    [SerializeField] private AudioClip respawnSFX;
    [SerializeField, Range(0f, 1f)] private float respawnVolume = 1f;

    private AudioSource _audioSource;

    private Vector3 _defaultSpawnPosition;
    private Quaternion _defaultSpawnRotation;

    private Vector3 _respawnPosition;
    private Quaternion _respawnRotation;

    private bool _respawnInverted;
    private bool _respawnMirrorDimension;

    private int _currentCheckpointIndex = -1;

    private bool _isRespawning;
    private bool _isWinning;
    private Coroutine _checkpointRoutine;

    private string IndexKey => $"{saveID}_CheckpointIndex";
    private string Key(string suffix) => $"{saveID}_{suffix}";

    public bool IsRespawning => _isRespawning;
    public bool IsWinning => _isWinning;
    public int CurrentCheckpointIndex => _currentCheckpointIndex;
    public bool RespawnInMirrorDimension => _respawnMirrorDimension;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = false;
        _audioSource.spatialBlend = 0f;

        if (player == null ||
            playerRigidbody == null ||
            playerController == null ||
            dimensionPortal == null)
        {
            Debug.LogError("GameplayManager: Player or DimensionPortal references are missing.", this);
            enabled = false;
            return;
        }

        _defaultSpawnPosition = playerRigidbody.position;
        _defaultSpawnRotation = playerRigidbody.rotation;

        _respawnPosition = _defaultSpawnPosition;
        _respawnRotation = _defaultSpawnRotation;

        _respawnInverted = initialSpawnInverted;
        _respawnMirrorDimension = dimensionPortal.StartingDimensionIsMirror;

        if (checkpointTriggers == null)
            checkpointTriggers = new Transform[0];

        SetupCanvasGroup(respawnGroup);
        SetupCanvasGroup(checkpointGroup);
        SetupCanvasGroup(winScreenGroup);

        if (creditsContent != null)
            creditsContent.SetActive(false);
    }

    private void Start()
    {
        ContinueGame();
    }

    private static void SetupCanvasGroup(CanvasGroup group)
    {
        if (group == null)
            return;

        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        group.gameObject.SetActive(false);
    }

    public void ContinueGame()
    {
        int savedIndex = PlayerPrefs.GetInt(IndexKey, -1);

        bool validSavedIndex =
            savedIndex >= 0 &&
            savedIndex < checkpointTriggers.Length;

        if (validSavedIndex && HasSavedPose())
        {
            _currentCheckpointIndex = savedIndex;
            LoadSavedPose();
        }
        else
        {
            _currentCheckpointIndex = -1;
            UseDefaultSpawn();
        }

        PlacePlayerAtRespawnPoint();
    }

    public void StartNewGame()
    {
        PlayerPrefs.DeleteKey(IndexKey);
        PlayerPrefs.DeleteKey(Key("PosX"));
        PlayerPrefs.DeleteKey(Key("PosY"));
        PlayerPrefs.DeleteKey(Key("PosZ"));
        PlayerPrefs.DeleteKey(Key("RotX"));
        PlayerPrefs.DeleteKey(Key("RotY"));
        PlayerPrefs.DeleteKey(Key("RotZ"));
        PlayerPrefs.DeleteKey(Key("RotW"));
        PlayerPrefs.DeleteKey(Key("Inverted"));
        PlayerPrefs.DeleteKey(Key("MirrorDimension"));
        PlayerPrefs.Save();

        _currentCheckpointIndex = -1;

        UseDefaultSpawn();
        PlacePlayerAtRespawnPoint();
    }

    private void UseDefaultSpawn()
    {
        _respawnPosition = _defaultSpawnPosition;
        _respawnRotation = _defaultSpawnRotation;
        _respawnInverted = initialSpawnInverted;
        _respawnMirrorDimension = dimensionPortal.StartingDimensionIsMirror;
    }

    private bool HasSavedPose()
    {
        return PlayerPrefs.HasKey(Key("PosX")) &&
               PlayerPrefs.HasKey(Key("PosY")) &&
               PlayerPrefs.HasKey(Key("PosZ")) &&
               PlayerPrefs.HasKey(Key("RotX")) &&
               PlayerPrefs.HasKey(Key("RotY")) &&
               PlayerPrefs.HasKey(Key("RotZ")) &&
               PlayerPrefs.HasKey(Key("RotW")) &&
               PlayerPrefs.HasKey(Key("Inverted"));
    }

    private void LoadSavedPose()
    {
        _respawnPosition = new Vector3(
            PlayerPrefs.GetFloat(Key("PosX")),
            PlayerPrefs.GetFloat(Key("PosY")),
            PlayerPrefs.GetFloat(Key("PosZ"))
        );

        _respawnRotation = new Quaternion(
            PlayerPrefs.GetFloat(Key("RotX")),
            PlayerPrefs.GetFloat(Key("RotY")),
            PlayerPrefs.GetFloat(Key("RotZ")),
            PlayerPrefs.GetFloat(Key("RotW"))
        ).normalized;

        _respawnInverted = PlayerPrefs.GetInt(Key("Inverted")) == 1;

        _respawnMirrorDimension = PlayerPrefs.GetInt(
            Key("MirrorDimension"),
            dimensionPortal.StartingDimensionIsMirror ? 1 : 0
        ) == 1;
    }

    private void SaveCurrentPlayerPose()
    {
        _respawnPosition = playerRigidbody.position;
        _respawnRotation = playerRigidbody.rotation;
        _respawnInverted = playerController.IsInverted;
        _respawnMirrorDimension = dimensionPortal.IsMirrorDimension;

        PlayerPrefs.SetInt(IndexKey, _currentCheckpointIndex);

        PlayerPrefs.SetFloat(Key("PosX"), _respawnPosition.x);
        PlayerPrefs.SetFloat(Key("PosY"), _respawnPosition.y);
        PlayerPrefs.SetFloat(Key("PosZ"), _respawnPosition.z);

        PlayerPrefs.SetFloat(Key("RotX"), _respawnRotation.x);
        PlayerPrefs.SetFloat(Key("RotY"), _respawnRotation.y);
        PlayerPrefs.SetFloat(Key("RotZ"), _respawnRotation.z);
        PlayerPrefs.SetFloat(Key("RotW"), _respawnRotation.w);

        PlayerPrefs.SetInt(Key("Inverted"), _respawnInverted ? 1 : 0);
        PlayerPrefs.SetInt(Key("MirrorDimension"), _respawnMirrorDimension ? 1 : 0);

        PlayerPrefs.Save();
    }

    public void TrySetCheckpoint(Collider other)
    {
        if (_isRespawning || _isWinning || other == null || playerController.IsSwitching)
            return;

        int checkpointIndex = FindCheckpointIndex(other);

        if (checkpointIndex < 0)
            return;

        if (checkpointLayer.value != 0 &&
            !MatchesLayerInHierarchy(other.transform, checkpointLayer))
        {
            if (debugCheckpoints)
            {
                Debug.LogWarning(
                    $"Checkpoint '{other.name}' ignored: its hierarchy does not match Checkpoint Layer.",
                    other
                );
            }

            return;
        }

        if (checkpointIndex != _currentCheckpointIndex + 1)
        {
            if (debugCheckpoints)
            {
                Debug.LogWarning(
                    $"Checkpoint '{other.name}' ignored. Expected checkpoint index " +
                    $"{_currentCheckpointIndex + 1}, but this is index {checkpointIndex}. " +
                    "Check the Checkpoint Triggers array order.",
                    other
                );
            }

            return;
        }

        _currentCheckpointIndex = checkpointIndex;

        SaveCurrentPlayerPose();

        bool isLastCheckpoint =
            checkpointIndex == checkpointTriggers.Length - 1;

        if (isLastCheckpoint)
            BeginWinSequence();
        else
            ShowCheckpointNotification();

        if (debugCheckpoints)
        {
            Debug.Log(
                $"Checkpoint saved: {checkpointIndex + 1} | " +
                $"Position: {_respawnPosition} | " +
                $"Mirror: {_respawnMirrorDimension}",
                this
            );
        }
    }

    private int FindCheckpointIndex(Collider other)
    {
        for (int i = 0; i < checkpointTriggers.Length; i++)
        {
            Transform checkpoint = checkpointTriggers[i];

            if (checkpoint == null)
                continue;

            Transform hit = other.transform;

            if (hit == checkpoint ||
                hit.IsChildOf(checkpoint) ||
                checkpoint.IsChildOf(hit))
            {
                return i;
            }
        }

        return -1;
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

    private void ShowCheckpointNotification()
    {
        if (checkpointGroup == null || checkpointText == null)
            return;

        if (_checkpointRoutine != null)
            StopCoroutine(_checkpointRoutine);

        _checkpointRoutine = StartCoroutine(CheckpointNotificationRoutine());
    }

    private IEnumerator CheckpointNotificationRoutine()
    {
        checkpointText.text = checkpointMessage;
        checkpointGroup.gameObject.SetActive(true);
        checkpointGroup.alpha = 0f;

        yield return FadeGroup(
            checkpointGroup,
            1f,
            notificationFadeDuration
        );

        yield return new WaitForSecondsRealtime(notificationDuration);

        yield return FadeGroup(
            checkpointGroup,
            0f,
            notificationFadeDuration
        );

        checkpointGroup.gameObject.SetActive(false);
        _checkpointRoutine = null;
    }

    private void BeginWinSequence()
    {
        if (_isWinning)
            return;

        _isWinning = true;

        if (_checkpointRoutine != null)
        {
            StopCoroutine(_checkpointRoutine);
            _checkpointRoutine = null;
        }

        if (checkpointGroup != null)
            checkpointGroup.gameObject.SetActive(false);

        playerController.enabled = false;

        playerRigidbody.linearVelocity = Vector3.zero;
        playerRigidbody.angularVelocity = Vector3.zero;
        playerRigidbody.isKinematic = true;

        if (winScreenGroup != null)
        {
            winScreenGroup.gameObject.SetActive(true);
            winScreenGroup.alpha = 1f;
            winScreenGroup.interactable = true;
            winScreenGroup.blocksRaycasts = true;
        }
        else
        {
            Debug.LogWarning(
                "GameplayManager: Win Screen CanvasGroup is not assigned.",
                this
            );
        }

        if (creditsContent != null)
            creditsContent.SetActive(true);

        StartCoroutine(WinSequenceRoutine());
    }

    private IEnumerator WinSequenceRoutine()
    {
        yield return new WaitForSecondsRealtime(winScreenDuration);
        SceneManager.LoadScene(0);
    }

    public void RespawnFromVoid()
    {
        BeginRespawn(voidMessage);
    }

    public void RespawnFromSpike()
    {
        BeginRespawn(spikeMessage);
    }

    public void RespawnFromLaser()
    {
        BeginRespawn(laserMessage);
    }

    private void BeginRespawn(string message)
    {
        if (_isRespawning || _isWinning)
            return;

        StartCoroutine(RespawnRoutine(message));
    }

    private IEnumerator RespawnRoutine(string message)
    {
        _isRespawning = true;

        if (_checkpointRoutine != null)
        {
            StopCoroutine(_checkpointRoutine);
            _checkpointRoutine = null;
        }

        if (checkpointGroup != null)
            checkpointGroup.gameObject.SetActive(false);

        playerController.enabled = false;

        playerRigidbody.linearVelocity = Vector3.zero;
        playerRigidbody.angularVelocity = Vector3.zero;
        playerRigidbody.isKinematic = true;

        if (respawnText != null)
            respawnText.text = message;

        if (respawnGroup != null)
        {
            respawnGroup.gameObject.SetActive(true);
            respawnGroup.alpha = 0f;
        }

        yield return FadeGroup(respawnGroup, 1f, fadeInDuration);
        yield return new WaitForSecondsRealtime(respawnHoldDuration);

        dimensionPortal.SetDimensionInstant(_respawnMirrorDimension);

        player.SetPositionAndRotation(
            _respawnPosition,
            _respawnRotation
        );

        playerRigidbody.position = _respawnPosition;
        playerRigidbody.rotation = _respawnRotation;

        playerController.RestoreGravityState(_respawnInverted);
        playerController.SetInvertControls(_respawnMirrorDimension);

        Physics.SyncTransforms();

        playerRigidbody.linearVelocity = Vector3.zero;
        playerRigidbody.angularVelocity = Vector3.zero;
        playerRigidbody.isKinematic = false;

        playerController.enabled = true;

        if (respawnSFX != null)
            _audioSource.PlayOneShot(respawnSFX, respawnVolume);

        yield return new WaitForFixedUpdate();
        yield return FadeGroup(respawnGroup, 0f, fadeOutDuration);

        if (respawnGroup != null)
            respawnGroup.gameObject.SetActive(false);

        _isRespawning = false;
    }

    private void PlacePlayerAtRespawnPoint()
    {
        dimensionPortal.SetDimensionInstant(_respawnMirrorDimension);

        playerController.enabled = false;

        playerRigidbody.linearVelocity = Vector3.zero;
        playerRigidbody.angularVelocity = Vector3.zero;
        playerRigidbody.isKinematic = true;

        player.SetPositionAndRotation(
            _respawnPosition,
            _respawnRotation
        );

        playerRigidbody.position = _respawnPosition;
        playerRigidbody.rotation = _respawnRotation;

        playerController.RestoreGravityState(_respawnInverted);
        playerController.SetInvertControls(_respawnMirrorDimension);

        Physics.SyncTransforms();

        playerRigidbody.isKinematic = false;
        playerController.enabled = true;
    }

    private static IEnumerator FadeGroup(
        CanvasGroup group,
        float target,
        float duration)
    {
        if (group == null)
            yield break;

        if (duration <= 0f)
        {
            group.alpha = target;
            yield break;
        }

        float start = group.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            group.alpha = Mathf.Lerp(
                start,
                target,
                Mathf.Clamp01(elapsed / duration)
            );

            yield return null;
        }

        group.alpha = target;
    }
}
