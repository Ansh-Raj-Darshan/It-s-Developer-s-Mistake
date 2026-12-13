
using TMPro;
using UnityEngine;

public sealed class PlayerRaycast : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private TMP_Text interactionText;

    [Header("Interaction")]
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private LayerMask interactionMask = ~0;
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("Prompts")]
    [SerializeField] private string openPrompt = "Press E to Open";
    [SerializeField] private string closePrompt = "Press E to Close";

    private DoorController _currentDoor;

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();

        if (interactionText != null)
            interactionText.enabled = false;
    }

    private void Update()
    {
        UpdateTarget();

        if (_currentDoor == null)
            return;

        UpdatePrompt();

        if (Input.GetKeyDown(interactKey))
        {
            _currentDoor.Interact();
            UpdatePrompt();
        }
    }

    private void UpdateTarget()
    {
        DoorController target = null;

        if (playerCamera != null)
        {
            Ray ray = new Ray(
                playerCamera.transform.position,
                playerCamera.transform.forward
            );

            if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                interactionDistance,
                interactionMask,
                QueryTriggerInteraction.Ignore))
            {
                target = hit.collider.GetComponentInParent<DoorController>();
            }
        }

        _currentDoor = target;

        if (interactionText != null)
            interactionText.enabled = _currentDoor != null;
    }

    private void UpdatePrompt()
    {
        if (interactionText == null || _currentDoor == null)
            return;

        string prompt = _currentDoor.IsOpen
            ? closePrompt
            : openPrompt;

        if (interactionText.text != prompt)
            interactionText.text = prompt;
    }
}
