using System;
using UnityEngine;

public sealed class TimeManager : MonoBehaviour
{
    [SerializeField] private RunCoordinator run;
    [SerializeField, Min(0.01f)] private float nominalCapacitySeconds = 45f;
    [SerializeField, Min(0f)] private float baseDrainSecondsPerSecond = 1f;
    [SerializeField, Min(0f)] private float sectionDrainIncreaseSecondsPerSecond = 0.08f;
    [SerializeField, Min(0f)] private float overtimeDrainMultiplier = 1.3f;

    private int completedSections;

    public event Action<float> Changed;

    public float NominalCapacitySeconds => nominalCapacitySeconds;
    public float MaximumCapacitySeconds => nominalCapacitySeconds * 2f;
    public float RemainingSeconds { get; private set; }
    public float TimeMultiplier { get; private set; } = 1f;
    public bool Overtime => RemainingSeconds > nominalCapacitySeconds;
    public float DrainMultiplier => TimeMultiplier * (Overtime ? overtimeDrainMultiplier : 1f);
    public float DrainSecondsPerSecond =>
        (baseDrainSecondsPerSecond + completedSections * sectionDrainIncreaseSecondsPerSecond) * DrainMultiplier;

    private bool Running => run.State == RunState.Playing && !run.InTutorial;

    internal void ResetForNewRun()
    {
        RemainingSeconds = nominalCapacitySeconds;
        TimeMultiplier = 1f;
        completedSections = 0;
    }

    internal void CompleteSection() => completedSections++;

    public void AddSeconds(float amountSeconds)
    {
        if (amountSeconds > 0f)
            SetRemainingSeconds(Mathf.Min(RemainingSeconds + amountSeconds, MaximumCapacitySeconds));
    }

    public void RemoveSeconds(float amountSeconds)
    {
        if (Running && amountSeconds > 0f)
            SetRemainingSeconds(Mathf.Max(0f, RemainingSeconds - amountSeconds));
    }

    public void SetTimeMultiplier(float multiplier) => TimeMultiplier = Mathf.Max(0f, multiplier);

    private void SetRemainingSeconds(float remainingSeconds)
    {
        float changeSeconds = remainingSeconds - RemainingSeconds;
        RemainingSeconds = remainingSeconds;
        if (changeSeconds != 0f)
            Changed?.Invoke(changeSeconds);
    }

    private void Update()
    {
        if (Running)
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - DrainSecondsPerSecond * Time.deltaTime);
    }
}
