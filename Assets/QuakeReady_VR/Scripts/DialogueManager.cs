using System.Collections;
using UnityEngine;
using TMPro;

namespace QuakeReady
{
    [System.Serializable]
    public class DialogueLine
    {
        public string speaker;
        [TextArea(2, 4)] public string text;
    }

    // IN309 Week 13: UI & Dialogue System with NPC (DialogueManager_for_NPC), for Mr. Lin in the classroom.
    // The dialogue box types its text letter by letter; Next shows the next line (a click while typing shows the whole line);
    // on the last line the button says Close. "Talk to Mr. Lin" shows only when the player stands near him; walking away
    // closes the dialogue. The NPC plays Talking during the dialogue and goes back to Idle after it (when its Animator
    // has the bool IsTalking). Buttons are clicked with the controller ray and TRIGGER.
    public class DialogueManager : MonoBehaviour
    {
        [Header("Dialogue")]
        public DialogueLine[] lines;
        public float typingSpeed = 0.03f;

        [Header("UI")]
        public GameObject dialoguePanel;
        public TMP_Text speakerText;
        public TMP_Text dialogueText;
        public TMP_Text nextButtonText;
        public GameObject talkButton;

        [Header("NPC Interaction")]
        public Transform player;
        public Transform npc;
        public Animator npcAnimator;
        public float interactionDistance = 3f;

        private int index = 0;
        private bool typing = false;
        private bool isDialogueActive = false;
        private bool isPlayerNear = false;

        public bool IsActive { get { return isDialogueActive; } }
        public int Index { get { return index; } }

        void Start()
        {
            if (player == null && Camera.main != null) player = Camera.main.transform;
            dialoguePanel.SetActive(false);
            talkButton.SetActive(false);
            SetTalking(false);
        }

        void SetTalking(bool on)
        {
            if (npcAnimator == null || npcAnimator.runtimeAnimatorController == null) return;
            foreach (var p in npcAnimator.parameters)
                if (p.name == "IsTalking" && p.type == AnimatorControllerParameterType.Bool) { npcAnimator.SetBool("IsTalking", on); return; }
        }

        void Update()
        {
            if (player == null || npc == null) return;
            // Detect the distance between player and NPC (on the same floor)
            Vector3 d = player.position - npc.position;
            bool sameFloor = Mathf.Abs(d.y) < 2.5f;
            d.y = 0f;
            isPlayerNear = sameFloor && d.magnitude <= interactionDistance;

            if (isPlayerNear)
            {
                // Show the Talk button only when not talking
                talkButton.SetActive(!isDialogueActive);
            }
            else
            {
                // Hide the Talk button when the player leaves
                talkButton.SetActive(false);
                if (isDialogueActive) CloseDialogue();
            }
        }

        public void StartDialogue()
        {
            // Prevent dialogue from starting out of range
            if (!isPlayerNear || isDialogueActive) return;
            if (lines == null || lines.Length == 0) return;
            index = 0;
            isDialogueActive = true;
            dialoguePanel.SetActive(true);
            talkButton.SetActive(false);
            SetTalking(true);                       // Start NPC talking animation
            ShowLine();
        }

        public void Next()
        {
            if (!isDialogueActive) return;
            // Show the whole line if still typing
            if (typing)
            {
                StopAllCoroutines();
                dialogueText.maxVisibleCharacters = 99999;
                typing = false;
                return;
            }
            index++;
            if (index < lines.Length) ShowLine();
            else CloseDialogue();
        }

        void ShowLine()
        {
            speakerText.text = lines[index].speaker;
            dialogueText.text = lines[index].text;
            nextButtonText.text = index == lines.Length - 1 ? "Close" : "Next";
            StopAllCoroutines();
            StartCoroutine(TypeLine());
        }

        IEnumerator TypeLine()
        {
            typing = true;
            dialogueText.maxVisibleCharacters = 0;
            dialogueText.ForceMeshUpdate();
            int total = dialogueText.textInfo.characterCount;
            for (int i = 0; i <= total; i++)
            {
                dialogueText.maxVisibleCharacters = i;
                yield return new WaitForSeconds(typingSpeed);
            }
            typing = false;
        }

        public void CloseDialogue()
        {
            StopAllCoroutines();
            typing = false;
            isDialogueActive = false;
            dialoguePanel.SetActive(false);
            SetTalking(false);                      // Return NPC to Idle animation
            talkButton.SetActive(isPlayerNear);     // Show Talk button only if the player is nearby
        }
    }
}
