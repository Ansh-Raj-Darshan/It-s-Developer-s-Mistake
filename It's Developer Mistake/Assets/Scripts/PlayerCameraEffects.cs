
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera), typeof(AudioSource))]
public sealed class PlayerCameraEffects : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GravityPlayerController player;
    [SerializeField] private ParticleSystem speedLines;
    [SerializeField] private Volume sprintVolume;

    [Header("Sprint FOV")]
    [SerializeField] private float sprintFovBoost = 10f;
    [SerializeField] private float fovSmoothness = 7f;

    [Header("Sprint Volume")]
    [SerializeField, Range(0f, 1f)] private float sprintVolumeWeight = 1f;
    [SerializeField] private float volumeBlendSpeed = 5f;

    [Header("Head Bob")]
    [SerializeField] private float walkBobFrequency = 9f;
    [SerializeField] private float sprintBobFrequency = 14f;
    [SerializeField] private float walkBobAmount = 0.025f;
    [SerializeField] private float sprintBobAmount = 0.04f;
    [SerializeField] private float sideBobAmount = 0.012f;
    [SerializeField] private float bobSmoothing = 10f;

    [Header("Camera Shake")]
    [SerializeField] private float jumpShake = 0.018f;
    [SerializeField] private float sprintJumpShake = 0.03f;
    [SerializeField] private float landingShake = 0.09f;
    [SerializeField] private float gravitySwitchShake = 0.11f;
    [SerializeField] private float shakeFrequency = 18f;
    [SerializeField] private float shakeRotationMultiplier = 8f;

    [Header("Audio - SFX")]
    [SerializeField] private AudioClip jumpSFX;
    [SerializeField] private AudioClip landingSFX;
    [SerializeField] private AudioClip gravitySwitchSFX;

    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

    [Header("Footsteps")]
    [SerializeField] private AudioSource footstepAudioSource;
    [SerializeField] private AudioClip footstepSFX;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.7f;
    [SerializeField] private float walkPitch = 1f;
    [SerializeField] private float sprintPitch = 1.2f;
    [SerializeField] private float footstepFadeSpeed = 8f;

    private Camera _camera;
    private AudioSource _audioSource;

    private Vector3 _baseLocalPosition;
    private Quaternion _baseLocalRotation;
    private Vector3 _bobOffset;

    private float _baseFov;
    private float _bobPhase;

    private float _shakeTimer;
    private float _shakeDuration;
    private float _shakeStrength;
    private float _noiseSeed;

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        _audioSource = GetComponent<AudioSource>();

        if (player == null)
        {
            Debug.LogError("Player reference is missing.", this);
            enabled = false;
            return;
        }

        _baseLocalPosition = transform.localPosition;
        _baseLocalRotation = transform.localRotation;
        _baseFov = _camera.fieldOfView;

        _noiseSeed = Random.Range(0f, 1000f);

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;

        if (footstepAudioSource != null)
        {
            footstepAudioSource.playOnAwake = false;
            footstepAudioSource.loop = true;
            footstepAudioSource.volume = 0f;
            footstepAudioSource.clip = footstepSFX;
        }

        if (sprintVolume != null)
            sprintVolume.weight = 0f;
    }

    private void OnEnable()
    {
        if (player == null)
            return;

        player.Jumped += HandleJump;
        player.Landed += HandleLanding;
        player.GravitySwitched += HandleGravitySwitch;
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.Jumped -= HandleJump;
            player.Landed -= HandleLanding;
            player.GravitySwitched -= HandleGravitySwitch;
        }

        if (sprintVolume != null)
            sprintVolume.weight = 0f;

        if (speedLines != null)
            speedLines.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        if (footstepAudioSource != null)
        {
            footstepAudioSource.Stop();
            footstepAudioSource.volume = 0f;
        }

        _audioSource.Stop();
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        UpdateSprintEffects(deltaTime);
        UpdateFootsteps(deltaTime);
        UpdateFOV(deltaTime);
        UpdateCameraMotion(deltaTime);
    }

    private void UpdateSprintEffects(float deltaTime)
    {
        bool isSprinting = player.IsSprinting;

        if (speedLines != null)
        {
            if (isSprinting && !speedLines.isPlaying)
            {
                speedLines.Play();
            }
            else if (!isSprinting && speedLines.isPlaying)
            {
                speedLines.Stop(
                    true,
                    ParticleSystemStopBehavior.StopEmitting
                );
            }
        }

        if (sprintVolume == null)
            return;

        float targetWeight = isSprinting ? sprintVolumeWeight : 0f;

        sprintVolume.weight = Mathf.MoveTowards(
            sprintVolume.weight,
            targetWeight,
            volumeBlendSpeed * deltaTime
        );
    }

    private void UpdateFootsteps(float deltaTime)
    {
        if (footstepAudioSource == null)
            return;

        bool shouldPlay =
            footstepSFX != null &&
            player.IsGrounded &&
            player.MovementAmount > 0.1f;

        if (footstepAudioSource.clip != footstepSFX)
            footstepAudioSource.clip = footstepSFX;

        footstepAudioSource.loop = true;

        float targetVolume = shouldPlay
            ? footstepVolume
            : 0f;

        float targetPitch = player.IsSprinting
            ? sprintPitch
            : walkPitch;

        if (shouldPlay && !footstepAudioSource.isPlaying)
            footstepAudioSource.Play();

        footstepAudioSource.volume = Mathf.MoveTowards(
            footstepAudioSource.volume,
            targetVolume,
            footstepFadeSpeed * deltaTime
        );

        if (shouldPlay)
        {
            footstepAudioSource.pitch = Mathf.Lerp(
                footstepAudioSource.pitch,
                targetPitch,
                1f - Mathf.Exp(-6f * deltaTime)
            );
        }

        if (!shouldPlay && footstepAudioSource.volume <= 0.001f)
            footstepAudioSource.Stop();
    }

    private void UpdateFOV(float deltaTime)
    {
        float targetFov = _baseFov;

        if (player.IsSprinting)
            targetFov += sprintFovBoost;

        float blend = 1f - Mathf.Exp(-fovSmoothness * deltaTime);

        _camera.fieldOfView = Mathf.Lerp(
            _camera.fieldOfView,
            targetFov,
            blend
        );
    }

    private void UpdateCameraMotion(float deltaTime)
    {
        UpdateHeadBob(deltaTime);
        UpdateShake(deltaTime);
    }

    private void UpdateHeadBob(float deltaTime)
    {
        Vector3 targetBob = Vector3.zero;

        if (player.IsGrounded && player.MovementAmount > 0.05f)
        {
            float frequency = player.IsSprinting
                ? sprintBobFrequency
                : walkBobFrequency;

            float amplitude = player.IsSprinting
                ? sprintBobAmount
                : walkBobAmount;

            _bobPhase += frequency * deltaTime;

            targetBob.y = Mathf.Sin(_bobPhase) * amplitude;
            targetBob.x = Mathf.Cos(_bobPhase * 0.5f) * sideBobAmount;
        }
        else
        {
            _bobPhase = 0f;
        }

        float blend = 1f - Mathf.Exp(-bobSmoothing * deltaTime);

        _bobOffset = Vector3.Lerp(
            _bobOffset,
            targetBob,
            blend
        );
    }

    private void UpdateShake(float deltaTime)
    {
        Vector3 shakePosition = Vector3.zero;
        Vector3 shakeRotation = Vector3.zero;

        if (_shakeTimer > 0f)
        {
            _shakeTimer = Mathf.Max(0f, _shakeTimer - deltaTime);

            float progress = 1f - Mathf.Clamp01(
                _shakeTimer / _shakeDuration
            );

            float envelope = Mathf.Sin(progress * Mathf.PI);
            float noiseTime = progress * shakeFrequency;

            float noiseX = (
                Mathf.PerlinNoise(_noiseSeed, noiseTime) - 0.5f
            ) * 2f;

            float noiseY = (
                Mathf.PerlinNoise(_noiseSeed + 17.3f, noiseTime) - 0.5f
            ) * 2f;

            float strength = _shakeStrength * envelope;

            shakePosition = new Vector3(
                noiseX,
                noiseY,
                0f
            ) * strength;

            shakeRotation = new Vector3(
                noiseY,
                -noiseX,
                -noiseX
            ) * (strength * shakeRotationMultiplier);

            if (_shakeTimer <= 0f)
                _shakeStrength = 0f;
        }

        Vector3 sprintRumble = Vector3.zero;

        if (player.IsSprinting)
        {
            float time = Time.time * 18f;

            sprintRumble = new Vector3(
                Mathf.Sin(time) * 0.004f,
                Mathf.Cos(time * 1.4f) * 0.003f,
                0f
            );
        }

        transform.localPosition =
            _baseLocalPosition +
            _bobOffset +
            shakePosition +
            sprintRumble;

        transform.localRotation =
            _baseLocalRotation *
            Quaternion.Euler(shakeRotation);
    }

    private void HandleJump()
    {
        AddShake(
            player.IsSprinting ? sprintJumpShake : jumpShake,
            0.14f
        );

        PlaySFX(jumpSFX);
    }

    private void HandleLanding()
    {
        AddShake(landingShake, 0.22f);
        PlaySFX(landingSFX);
    }

    private void HandleGravitySwitch()
    {
        AddShake(gravitySwitchShake, 0.28f);
        PlaySFX(gravitySwitchSFX);
    }

    private void AddShake(float strength, float duration)
    {
        if (_shakeTimer <= 0f)
        {
            _shakeStrength = strength;
            _shakeDuration = duration;
            _shakeTimer = duration;
            return;
        }

        if (strength >= _shakeStrength)
        {
            _shakeStrength = strength;
            _shakeDuration = duration;
            _shakeTimer = duration;
        }
    }

    private void PlaySFX(AudioClip clip)
    {
        if (clip != null)
            _audioSource.PlayOneShot(clip, sfxVolume);
    }
}
