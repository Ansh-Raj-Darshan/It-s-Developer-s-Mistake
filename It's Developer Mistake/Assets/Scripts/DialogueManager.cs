
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DialogueManager : MonoBehaviour
{
    [Serializable]
    public class DialogueLine
    {
        [TextArea(2, 5)]
        public string dialogue;

        [Header("Dialogue Visibility")]
        public bool anyDialogue = true;

        [Header("Image Object")]
        public GameObject imageObject;

        [Tooltip("Replace the active image when moving forward.")]
        public bool newObject;
    }

    [Header("Dialogue Settings")]
    [SerializeField] private List<DialogueLine> dialogueBundle = new();

    [SerializeField] private TextMeshProUGUI dialogueText;
    [SerializeField] private CanvasGroup dialogueCanvas;
    [SerializeField] private GameObject dialoguePanel;

    [Header("Typewriter Settings")]
    [SerializeField, Min(1f)] private float charactersPerSecond = 35f;

    [Header("Scene Settings")]
    [SerializeField] private int endingSceneIndex = 1;

    private int currentDialogueIndex = -1;
    private GameObject activeImageObject;

    private bool isRunning;
    private bool isTyping;

    private Coroutine typingCoroutine;

    private void Awake()
    {
        isRunning = false;
        currentDialogueIndex = -1;

        StopTyping();

        SetCanvasVisibility(false);

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);

        HideAllImages();

        if (dialogueText != null)
        {
            dialogueText.text = string.Empty;
            dialogueText.maxVisibleCharacters = 0;
        }
    }

    private void Update()
    {
        if (!isRunning)
            return;

        if (Input.GetKeyDown(KeyCode.RightArrow))
        {
            if (isTyping)
                CompleteTyping();
            else
                NextDialogue();
        }

        if (Input.GetKeyDown(KeyCode.LeftArrow))
            PreviousDialogue();
    }

    public void StartDialogues()
    {
        StopTyping();

        isRunning = false;
        currentDialogueIndex = -1;

        SetCanvasVisibility(false);
        HideAllImages();

        if (dialogueText != null)
        {
            dialogueText.text = string.Empty;
            dialogueText.maxVisibleCharacters = 0;
        }

        if (dialogueBundle == null || dialogueBundle.Count == 0)
        {
            if (dialoguePanel != null)
                dialoguePanel.SetActive(false);

            return;
        }

        currentDialogueIndex = 0;

        while (currentDialogueIndex < dialogueBundle.Count &&
               dialogueBundle[currentDialogueIndex] == null)
        {
            currentDialogueIndex++;
        }

        if (currentDialogueIndex >= dialogueBundle.Count)
        {
            currentDialogueIndex = -1;

            if (dialoguePanel != null)
                dialoguePanel.SetActive(false);

            return;
        }

        isRunning = true;

        if (dialoguePanel != null)
            dialoguePanel.SetActive(true);

        ShowDialogue(true, false);
    }

    private void NextDialogue()
    {
        int nextIndex = currentDialogueIndex + 1;

        while (nextIndex < dialogueBundle.Count &&
               dialogueBundle[nextIndex] == null)
        {
            nextIndex++;
        }

        if (nextIndex >= dialogueBundle.Count)
        {
            EndDialogues();
            return;
        }

        currentDialogueIndex = nextIndex;
        ShowDialogue(false, false);
    }

    private void PreviousDialogue()
    {
        int previousIndex = currentDialogueIndex - 1;

        while (previousIndex >= 0 &&
               dialogueBundle[previousIndex] == null)
        {
            previousIndex--;
        }

        if (previousIndex < 0)
            return;

        currentDialogueIndex = previousIndex;
        ShowDialogue(false, true);
    }

    private void ShowDialogue(bool firstDialogue, bool goingBack)
    {
        DialogueLine line = dialogueBundle[currentDialogueIndex];

        StopTyping();

        if (dialoguePanel != null && !dialoguePanel.activeSelf)
            dialoguePanel.SetActive(true);

        SetCanvasVisibility(line.anyDialogue);

        if (dialogueText != null)
        {
            dialogueText.text = line.dialogue ?? string.Empty;
            dialogueText.maxVisibleCharacters = 0;
            dialogueText.ForceMeshUpdate();

            if (!string.IsNullOrEmpty(dialogueText.text))
                typingCoroutine = StartCoroutine(TypeDialogue());
        }

        if (line.imageObject != null &&
            (firstDialogue || goingBack || line.newObject))
        {
            ReplaceImage(line.imageObject);
        }
    }

    private IEnumerator TypeDialogue()
    {
        isTyping = true;

        int totalCharacters = dialogueText.textInfo.characterCount;
        float delay = 1f / charactersPerSecond;

        for (int i = 0; i < totalCharacters; i++)
        {
            dialogueText.maxVisibleCharacters = i + 1;
            yield return new WaitForSeconds(delay);
        }

        dialogueText.maxVisibleCharacters = totalCharacters;

        isTyping = false;
        typingCoroutine = null;
    }

    private void CompleteTyping()
    {
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);

        typingCoroutine = null;
        isTyping = false;

        if (dialogueText != null)
            dialogueText.maxVisibleCharacters = int.MaxValue;
    }

    private void StopTyping()
    {
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);

        typingCoroutine = null;
        isTyping = false;
    }

    private void ReplaceImage(GameObject newImage)
    {
        if (activeImageObject != null &&
            activeImageObject != newImage)
        {
            activeImageObject.SetActive(false);
        }

        activeImageObject = newImage;
        activeImageObject.SetActive(true);
    }

    private void HideAllImages()
    {
        if (dialogueBundle == null)
            return;

        foreach (DialogueLine line in dialogueBundle)
        {
            if (line == null || line.imageObject == null)
                continue;

            GameObject image = line.imageObject;

            if (image == gameObject ||
                transform.IsChildOf(image.transform))
                continue;

            if (image.GetComponentInChildren<Camera>(true) != null)
                continue;

            image.SetActive(false);
        }

        activeImageObject = null;
    }

    private void SetCanvasVisibility(bool visible)
    {
        if (dialogueCanvas == null)
            return;

        dialogueCanvas.alpha = visible ? 1f : 0f;
        dialogueCanvas.interactable = visible;
        dialogueCanvas.blocksRaycasts = visible;
    }

    private void EndDialogues()
    {
        StopTyping();

        isRunning = false;
        currentDialogueIndex = -1;

        SetCanvasVisibility(false);

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);

        HideAllImages();

        if (dialogueText != null)
        {
             dialogueText.text = string.Empty;
         dialogueText.maxVisibleCharacters = 0;
        }

  SceneManager.LoadScene(endingSceneIndex);
    }
}
