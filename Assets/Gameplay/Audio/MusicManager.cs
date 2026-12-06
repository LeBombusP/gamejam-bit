using FmodResult = FMOD.RESULT;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

public sealed class MusicManager : MonoBehaviour
{
    [SerializeField] private EventReference introEvent;
    [SerializeField] private ShatterDirector shatter;
    [SerializeField] private bool playIntroOnStart;
    [SerializeField, Min(0f)] private float introStartupGraceSeconds = 1f;
    [SerializeField, Min(0)] private int firstRoomIntroMarkerMilliseconds = 19200;
    [SerializeField, Tooltip("Room events in room order: Blue, Red, Green.")]
    private EventReference[] roomCues;
    [SerializeField, Tooltip("Shop events in section order: Blue, Red, Green.")]
    private EventReference[] shopCues;

    [SerializeField] private AnimationCurve shatterPitch = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
    [SerializeField] private AnimationCurve shatterVolume = new(new Keyframe(0f, 1f),
        new Keyframe(.6f, 1f), new Keyframe(1f, 0f));
    [SerializeField, Range(.01f, 1f)] private float minimumPitch = .1f;
    [SerializeField, Range(.01f, 1f)] private float slowDownPitch = .6f;
    [SerializeField, Min(.01f)] private float shopExitFadeSeconds = 1.5f;

    private EventInstance current;
    private EventInstance prepared;
    private EventInstance fadingOut;
    private float fadingOutVolume;
    private float fadeInVolume = 1f;
    private FMOD.GUID preparedCue;
    private float introDeadlineSeconds;
    private float shatterAmount;
    private bool currentPaused;
    private bool debugPaused;
    private bool inShop;
    
    internal void SetShopActive(bool active)
    {
        if (inShop && !active)
            FadeOutCurrent();

        inShop = active;
        ApplyPlayback();
    }

    private void FadeOutCurrent()
    {
        if (!current.isValid())
            return;

        StopAndRelease(ref fadingOut);
        current.getVolume(out fadingOutVolume);
        fadingOut = current;
        current = default;
        fadeInVolume = 0f;
    }

    private void Update()
    {
        float fadeVolumeDelta = Time.unscaledDeltaTime / shopExitFadeSeconds;
        if (fadingOut.isValid())
        {
            fadingOutVolume -= fadeVolumeDelta;
            if (fadingOutVolume > 0f)
                fadingOut.setVolume(fadingOutVolume);
            else
                StopAndRelease(ref fadingOut);
        }

        if (fadeInVolume < 1f && current.isValid() && !currentPaused)
            fadeInVolume = Mathf.Min(1f, fadeInVolume + fadeVolumeDelta);

        ApplyPlayback();
    }
    
    private void OnEnable()
    {
        if (shatter != null)
        {
            shatter.AmountChanged += OnShatterAmountChanged;
            shatter.ReassemblyQueued += OnReassemblyQueued;
        }
    }

    private void OnDisable()
    {
        if (shatter != null)
        {
            shatter.AmountChanged -= OnShatterAmountChanged;
            shatter.ReassemblyQueued -= OnReassemblyQueued;
        }

        StopMusic();
    }

    internal bool TryPlayIntro()
    {
        if (!isActiveAndEnabled || !playIntroOnStart || !TryStart(introEvent, false, out EventInstance intro))
            return false;

        StopMusic();
        current = intro;
        introDeadlineSeconds = Time.unscaledTime + firstRoomIntroMarkerMilliseconds * .001f + introStartupGraceSeconds;
        return true;
    }

    internal bool TryFinishIntro()
    {
        if (current.isValid() && current.getTimelinePosition(out int positionMilliseconds) == FmodResult.OK)
        {
            if (positionMilliseconds >= firstRoomIntroMarkerMilliseconds)
                return true;

            if (Time.unscaledTime < introDeadlineSeconds)
                return false;
        }

        PlayRoom(RunSection.Blue, 0);
        return true;
    }

    internal bool TrySkipIntro() =>
        current.isValid() && current.setTimelinePosition(firstRoomIntroMarkerMilliseconds) == FmodResult.OK;

    internal void PlayRoom(RunSection section, int roomIndex)
    {
        PrepareRoom(section, roomIndex);
        CommitPreparedCue();
    }

    internal void PrepareRoom(RunSection section, int roomIndex)
    {
        int cueIndex = (int)section * RunCoordinator.RoomsPerSection + roomIndex;
        PrepareCue(roomCues, cueIndex, $"{section} room {roomIndex + 1}");
    }

    internal void PrepareShop(RunSection section) =>
        PrepareCue(shopCues, (int)section, $"{section} shop");

    private void PrepareCue(EventReference[] cues, int cueIndex, string cueName)
    {
        if (!isActiveAndEnabled)
            return;

        if (cues == null || cueIndex < 0 || cueIndex >= cues.Length || cues[cueIndex].IsNull)
        {
            StopAndRelease(ref prepared);
            Debug.LogError($"No FMOD music event is configured for {cueName}.", this);
            return;
        }

        EventReference cue = cues[cueIndex];
        if (prepared.isValid() && preparedCue.Equals(cue.Guid))
            return;

        StopAndRelease(ref prepared);
        if (TryStart(cue, true, out prepared))
            preparedCue = cue.Guid;
    }

    internal void CommitPreparedCue()
    {
        if (!prepared.isValid())
            return;

        StopAndRelease(ref current);
        current = prepared;
        prepared = default;
        currentPaused = true;
        ApplyPlayback();
    }

    internal void SetDebugPaused(bool paused)
    {
        debugPaused = paused;
        ApplyPlayback();
    }

    internal void StopMusic()
    {
        StopAndRelease(ref prepared);
        StopAndRelease(ref current);
        StopAndRelease(ref fadingOut);
        fadeInVolume = 1f;
        shatterAmount = 0f;
        currentPaused = false;
        debugPaused = false;
        inShop = false;
    }

    private bool TryStart(EventReference cue, bool paused, out EventInstance instance)
    {
        instance = default;
        if (cue.IsNull)
            return false;

        try
        {
            instance = RuntimeManager.CreateInstance(cue);
        }
        catch (System.Exception exception) when (exception is EventNotFoundException or
            SystemNotInitializedException or BankLoadException)
        {
            Debug.LogWarning($"FMOD music is unavailable. {exception.Message}", this);
            return false;
        }

        FmodResult result = instance.setVolume(paused ? 0f : 1f);
        if (result == FmodResult.OK) result = instance.setPaused(paused);
        if (result == FmodResult.OK) result = instance.start();
        if (result == FmodResult.OK)
            return true;

        Debug.LogWarning($"FMOD could not start the music cue {cue}. {result}", this);
        StopAndRelease(ref instance);
        return false;
    }

    private void OnShatterAmountChanged(float amount, bool reassembling)
    {
        shatterAmount = reassembling ? 0f : amount;
        ApplyPlayback();
    }

    private void OnReassemblyQueued() => OnShatterAmountChanged(0f, true);

    private void ApplyPlayback()
    {
        if (!current.isValid())
            return;

        bool covered = !inShop && shatterAmount >= 1f;
        bool paused = debugPaused || covered;
        float effectiveShatter = inShop ? 0f : shatterAmount;

        current.setVolume(covered ? 0f : Mathf.Clamp01(shatterVolume.Evaluate(effectiveShatter)) * fadeInVolume);
        current.setPitch(Mathf.Max(minimumPitch, shatterPitch.Evaluate(effectiveShatter)) * (Time.timeScale < 1f ? slowDownPitch : 1f));
        if (paused == currentPaused || current.setPaused(paused) != FmodResult.OK)
            return;

        currentPaused = paused;
        if (!paused)
            RuntimeManager.StudioSystem.update();
    }

    private static void StopAndRelease(ref EventInstance instance)
    {
        if (instance.isValid())
        {
            instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            instance.release();
        }

        instance = default;
    }
}
