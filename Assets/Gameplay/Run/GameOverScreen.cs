using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameOverScreen : MonoBehaviour
{
    [SerializeField] private RunCoordinator run;
    [SerializeField] private Canvas screen;
    [SerializeField] private TMP_Text stats;
    [SerializeField] private TMP_Text dialogue;
    [SerializeField, TextArea] private string[] dialogueLines;
    [SerializeField, Min(0.1f)] private float lineSeconds = 0.5f;
    [SerializeField, Min(1f)] private float charactersPerSecond = 40f;
    [SerializeField] private Button reborn;
    [SerializeField] private Button giveUp;
    [SerializeField] private string menuSceneName = "MainMenu";

    private void Awake()
    {
        reborn.onClick.AddListener(run.RestartRun);
        giveUp.onClick.AddListener(() => SceneManager.LoadScene(menuSceneName));
    }

    private void LateUpdate()
    {
        bool showing = run.State == RunState.TimeExpired;
        if (screen.enabled == showing)
            return;

        screen.enabled = showing;
        StopAllCoroutines();
        if (showing)
        {
            StartCoroutine(DialogueTyping.Play(stats, new[]
            {
                $"Survived {TimeSpan.FromSeconds(run.PlaySeconds):m\\:ss}",
                $"Rooms cleared {run.RoomsCleared}",
                $"Enemies slain {run.EnemiesSlain}",
                $"Deaths {run.Deaths}"
            }, lineSeconds, charactersPerSecond, true));
            StartCoroutine(DialogueTyping.Play(dialogue, new[] { dialogueLines[UnityEngine.Random.Range(0, dialogueLines.Length)] },
                lineSeconds, charactersPerSecond));
        }
    }
}
