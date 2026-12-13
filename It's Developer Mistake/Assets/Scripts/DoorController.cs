
using UnityEngine;

[RequireComponent(typeof(Animator), typeof(AudioSource))]
public sealed class DoorController : MonoBehaviour
{
    private static readonly int IsOpenHash =
        Animator.StringToHash("isopen");

    [Header("Audio")]
    [SerializeField] private AudioClip openSFX;
    [SerializeField] private AudioClip closeSFX;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

    private Animator _animator;
    private AudioSource _audioSource;
    private bool _isOpen;

    public bool IsOpen => _isOpen;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _audioSource = GetComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.loop = false;

        _isOpen = _animator.GetBool(IsOpenHash);
    }

    public void Interact()
    {
        _isOpen = !_isOpen;
        _animator.SetBool(IsOpenHash, _isOpen);

        AudioClip sound = _isOpen ? openSFX : closeSFX;

        if (sound != null)
            _audioSource.PlayOneShot(sound, sfxVolume);
    }
}
