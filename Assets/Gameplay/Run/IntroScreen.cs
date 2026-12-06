using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class IntroScreen : MonoBehaviour
{
    [SerializeField] private RunCoordinator run;
    [SerializeField] private Canvas screen;
    [SerializeField] private TMP_Text dialogue;
    [SerializeField, TextArea] private string[] lines;
    [SerializeField, Min(0.1f)] private float lineSeconds = 4f;
    [SerializeField, Min(1f)] private float charactersPerSecond = 30f;
    [SerializeField] private InputAction skip = new("Skip", binding: "<Keyboard>/space");

    private void OnEnable() => skip.Enable();

    private void OnDisable() => skip.Disable();

    private void LateUpdate()
    {
        bool showing = run.State == RunState.Intro;
        if (screen.enabled != showing)
        {
            screen.enabled = showing;
            StopAllCoroutines();
            if (showing)
                StartCoroutine(DialogueTyping.Play(dialogue, lines, lineSeconds, charactersPerSecond, true));
        }

        if (showing && skip.WasPressedThisFrame())
            run.SkipIntro();
    }
}
