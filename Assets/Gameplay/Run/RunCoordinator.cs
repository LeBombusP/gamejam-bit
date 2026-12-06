using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

public enum RunSection
{
    Blue,
    Red,
    Green
}

public enum RunState
{
    Swapping,
    Playing,
    TimeExpired,
    ConfigurationError,
    DebugPaused,
    Intro
}

[DefaultExecutionOrder(1000)]
public sealed class RunCoordinator : MonoBehaviour
{
    internal const int RoomsPerSection = 3;

    [Serializable]
    private struct SectionSettings
    {
        public RunRoom[] rooms;
        public AbilitySlot cardSlot;
        public Color handTint;
        public Color backGlowTint;
    }

    [SerializeField] private PlayerController player;
    [SerializeField, FormerlySerializedAs("time")] private TimeManager timeBar;
    [SerializeField] private ShatterDirector shatter;
    [SerializeField] private MusicManager music;
    [SerializeField] private CardChoiceMenu cardChoice;
    [SerializeField] private Transform[] roomSlots;
    [SerializeField, Tooltip("One per section in run order: Blue, Red, Green.")]
    private SectionSettings[] sections;
    [SerializeField] private RunRoom tutorialRoom;
    [SerializeField] private Transform tutorialSlot;
    [SerializeField] private string menuSceneName = "MainMenu";
    [SerializeField, Min(0.01f)] private float menuFadeSeconds = 1f;

    [Header("Run Timer")]
    [SerializeField, Min(0f)] private float roomBonusSeconds = 22f;

    private readonly RunRoom[] currentPrefabs = new RunRoom[RoomsPerSection];
    private readonly RunRoom[] currentRooms = new RunRoom[RoomsPerSection];
    private Loadout loadout;
    private PlayerCombat combat;
    private RoomShuffleBag[] pools;
    private int roomIndex;
    private int slainInRemovedRooms;
    private bool deathPending;
    private Coroutine roomTransition;
    private RunRoom tutorial;
    private float menuFade;

    public RunState State { get; private set; }
    public RunSection Section { get; private set; }
    public int RoomNumber => roomIndex + 1;
    public float PlaySeconds { get; private set; }
    public int RoomsCleared { get; private set; }
    public int Deaths { get; private set; }
    public int EnemiesSlain => slainInRemovedRooms + currentRooms.Sum(room => room != null ? room.SlainCount : 0);
    public static bool TutorialRequested { get; set; }
    public bool InTutorial => tutorial != null;
    private RunRoom CurrentRoom => InTutorial ? tutorial : currentRooms[roomIndex];
    private AbilitySlot CardSlot => sections[(int)Section].cardSlot;

    private void Awake()
    {
        if (player == null)
            return;

        player.SetGameplayInputEnabled(false);
        loadout = player.GetComponent<Loadout>();
        combat = player.GetComponent<PlayerCombat>();
    }

    private void OnEnable()
    {
        if (combat != null)
            combat.LethalHit += QueueDeath;
        if (loadout != null)
            loadout.TimeBar = timeBar;
    }

    private void OnDisable()
    {
        if (combat != null)
            combat.LethalHit -= QueueDeath;
        if (loadout != null && ReferenceEquals(loadout.TimeBar, timeBar))
            loadout.TimeBar = null;
    }

    private void Start() => StartRun(true);

    private void StartRun(bool allowIntro)
    {
        if (!isActiveAndEnabled || roomTransition != null || !TryBuildPools())
            return;

        StopGameplay();
        RemoveSection();
        RemoveTutorial();
        PlaySeconds = 0f;
        RoomsCleared = 0;
        Deaths = 0;
        slainInRemovedRooms = 0;
        timeBar.ResetForNewRun();
        SetSection(RunSection.Blue);
        loadout.ResetForNewRun();
        if (cardChoice != null)
            cardChoice.ResetForNewRun();
        combat.GodModeEnabled = false;
        LoadSection();
        if (TutorialRequested && tutorialRoom != null)
            tutorial = CreateRoom(tutorialRoom, tutorialSlot);
        TutorialRequested = false;
        TeleportToCurrentRoom();
        if (allowIntro && !InTutorial && music != null && music.TryPlayIntro())
        {
            State = RunState.Intro;
            return;
        }

        BeginPlayingRun();
    }

    public void RestartRun() => StartRun(false);

    internal void SkipIntro()
    {
        if (State == RunState.Intro && (music == null || !music.TrySkipIntro()))
            BeginPlayingRun();
    }

    private void BeginPlayingRun()
    {
        if (music != null)
        {
            music.StopMusic();
            music.PlayRoom(Section, roomIndex);
        }

        ActivateCurrentRoom();
    }

    internal bool TrySetDebugPaused(bool paused)
    {
        RunState requiredState = paused ? RunState.Playing : RunState.DebugPaused;
        if (State != requiredState || timeBar.RemainingSeconds <= 0f)
            return false;

        State = paused ? RunState.DebugPaused : RunState.Playing;
        player.SetGameplayInputEnabled(!paused);
        if (music != null)
            music.SetDebugPaused(paused);
        return true;
    }

    private void LateUpdate()
    {
        if (State == RunState.Intro)
        {
            if (music == null || music.TryFinishIntro())
                ActivateCurrentRoom();
            return;
        }

        if (State != RunState.Playing)
            return;

        PlaySeconds += Time.deltaTime;
        if (timeBar.RemainingSeconds <= 0f)
        {
            StopGameplay(finishKatanaAction: true);
            if (music != null)
                music.StopMusic();
            State = RunState.TimeExpired;
        }
        else if (deathPending)
        {
            Deaths++;
            StopGameplay(finishKatanaAction: true);
            BeginRoomTransition(RetryCurrentRoom);
        }
        else if (CurrentRoom.IsCleared)
        {
            if (InTutorial)
            {
                StopGameplay(finishKatanaAction: true);
                StartCoroutine(FadeToMenu());
            }
            else
                CompleteCurrentRoom();
        }
    }

    private void QueueDeath()
    {
        if (State == RunState.Playing)
            deathPending = true;
    }

    private void CompleteCurrentRoom()
    {
        StopGameplay(finishKatanaAction: true);
        RoomsCleared++;
        timeBar.AddSeconds(roomBonusSeconds);
        var (nextSection, nextRoomIndex) = GetNextRoom();
        bool opensShop = HasShopAfterCurrentRoom(nextRoomIndex);
        PrepareNextMusic(nextSection, nextRoomIndex, opensShop);

        BeginRoomTransition(() => AdvanceRoom(nextSection, nextRoomIndex),
            opensShop ? RunShopTransition(nextSection, nextRoomIndex) : null);
    }

    private IEnumerator FadeToMenu()
    {
        for (float elapsedSeconds = 0f; elapsedSeconds < menuFadeSeconds; elapsedSeconds += Time.deltaTime)
        {
            menuFade = elapsedSeconds / menuFadeSeconds;
            yield return null;
        }

        SceneManager.LoadScene(menuSceneName);
    }

    private void OnGUI()
    {
        if (menuFade <= 0f)
            return;

        GUI.color = new Color(0f, 0f, 0f, menuFade);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
    }

    private void SetSection(RunSection section)
    {
        Section = section;
        SectionSettings settings = sections[(int)section];
        combat.SetAreaEmission(settings.handTint);
        if (shatter != null)
            shatter.SetBackGlowTint(settings.backGlowTint);
    }

    private (RunSection Section, int RoomIndex) GetNextRoom()
    {
        int nextRoomIndex = (roomIndex + 1) % RoomsPerSection;
        RunSection nextSection = nextRoomIndex == 0 ? (RunSection)(((int)Section + 1) % pools.Length) : Section;
        return (nextSection, nextRoomIndex);
    }

    private bool HasShopAfterCurrentRoom(int nextRoomIndex) =>
        nextRoomIndex == 0 && cardChoice != null &&
        cardChoice.HasAvailableCard(CardSlot, loadout);

    private void PrepareNextMusic(RunSection nextSection, int nextRoomIndex, bool opensShop)
    {
        if (music == null)
            return;

        if (opensShop)
            music.PrepareShop(Section);
        else
            music.PrepareRoom(nextSection, nextRoomIndex);
    }
    
    private IEnumerator RunShopTransition(RunSection nextSection, int nextRoomIndex)
    {
        if (music != null)
        {
            music.CommitPreparedCue();
            music.SetShopActive(true);
            music.PrepareRoom(nextSection, nextRoomIndex);
        }

        try
        {
            yield return cardChoice.Choose(CardSlot, loadout);
        }
        finally
        {
            if (music != null)
                music.SetShopActive(false);
        }
    }

    private void RetryCurrentRoom()
    {
        if (InTutorial)
        {
            RemoveTutorial();
            tutorial = CreateRoom(tutorialRoom, tutorialSlot);
            return;
        }

        RemoveRoom(roomIndex);
        CreateRoom(roomIndex);
    }

    private void AdvanceRoom(RunSection nextSection, int nextRoomIndex)
    {
        roomIndex = nextRoomIndex;
        if (nextSection != Section)
        {
            timeBar.CompleteSection();
            loadout.RefreshPerkAfterSection();
            SetSection(nextSection);
            RemoveSection();
            LoadSection();
        }

        if (music != null)
            music.CommitPreparedCue();
    }

    private void BeginRoomTransition(Action swapRoom, IEnumerator whileCovered = null)
    {
        if (combat.FinishingKatanaAction || shatter != null || whileCovered != null)
        {
            roomTransition = StartCoroutine(PlayRoomTransition(swapRoom, whileCovered));
            return;
        }

        swapRoom();
        TeleportToCurrentRoom();
        ActivateCurrentRoom();
    }

    private IEnumerator PlayRoomTransition(Action swapRoom, IEnumerator whileCovered)
    {
        Action swapAndTeleport = () =>
        {
            swapRoom();
            TeleportToCurrentRoom();
        };
        try
        {
            while (combat.FinishingKatanaAction)
                yield return null;

            if (shatter != null)
                yield return shatter.Play(swapAndTeleport, whileCovered);
            else
            {
                yield return whileCovered;
                swapAndTeleport();
            }
            ActivateCurrentRoom();
        }
        finally
        {
            roomTransition = null;
        }
    }

    private void StopGameplay(bool finishKatanaAction = false)
    {
        State = RunState.Swapping;
        deathPending = false;
        player.SetGameplayInputEnabled(false);
        if (finishKatanaAction)
            combat.FinishKatanaAction();
        if (roomIndex < currentRooms.Length && CurrentRoom != null)
            CurrentRoom.SetGameplayActive(false);
    }

    private void TeleportToCurrentRoom() => player.TeleportTo(CurrentRoom.SpawnPose);

    private void ActivateCurrentRoom()
    {
        State = RunState.Playing;
        player.SetGameplayInputEnabled(true);
        CurrentRoom.SetGameplayActive(true);
        var (nextSection, nextRoomIndex) = GetNextRoom();
        PrepareNextMusic(nextSection, nextRoomIndex, HasShopAfterCurrentRoom(nextRoomIndex));
    }

    private void LoadSection()
    {
        roomIndex = 0;
        pools[(int)Section].DrawInto(currentPrefabs);
        for (int index = 0; index < RoomsPerSection; index++)
            CreateRoom(index);
    }

    private void CreateRoom(int index) => currentRooms[index] = CreateRoom(currentPrefabs[index], roomSlots[index]);

    private RunRoom CreateRoom(RunRoom prefab, Transform slot)
    {
        RunRoom instance = Instantiate(prefab, slot.position, slot.rotation, slot);
        instance.BindPlayer(player);
        return instance;
    }

    private void RemoveSection()
    {
        for (int index = 0; index < RoomsPerSection; index++)
            RemoveRoom(index);
    }

    private void RemoveRoom(int index)
    {
        RunRoom room = currentRooms[index];
        if (room == null)
            return;

        slainInRemovedRooms += room.SlainCount;
        DestroyRoom(room);
        currentRooms[index] = null;
    }

    private void RemoveTutorial()
    {
        if (tutorial == null)
            return;

        loadout.Unequip(AbilitySlot.Combat);
        DestroyRoom(tutorial);
        tutorial = null;
    }

    private static void DestroyRoom(RunRoom room)
    {
        room.gameObject.SetActive(false);
        Destroy(room.gameObject);
    }

    private bool TryBuildPools()
    {
        if (player == null || timeBar == null || loadout == null || combat == null || roomSlots == null ||
            roomSlots.Length != RoomsPerSection || new HashSet<Transform>(roomSlots).Count != RoomsPerSection ||
            Array.Exists(roomSlots, slot => slot == null))
            return ConfigurationError("Assign the player, time manager and three different room slots on Run Coordinator.");

        if (sections == null || sections.Length != Enum.GetValues(typeof(RunSection)).Length)
            return ConfigurationError("Assign one section per color on Run Coordinator: Blue, Red, Green.");

        var newPools = new RoomShuffleBag[sections.Length];
        for (int index = 0; index < sections.Length; index++)
        {
            var uniqueRooms = new HashSet<RunRoom>(sections[index].rooms ?? Array.Empty<RunRoom>());
            uniqueRooms.Remove(null);
            var section = (RunSection)index;
            if (uniqueRooms.Count < RoomsPerSection)
                return ConfigurationError($"The {section} pool needs at least three unique room prefabs.");

            foreach (RunRoom prefab in uniqueRooms)
            {
                if (prefab.gameObject.scene.IsValid())
                    return ConfigurationError($"The {section} pool entry {prefab.name} must be a prefab asset.");
                if (!prefab.TryValidate(out string error))
                    return ConfigurationError($"{section} pool, {prefab.name}. {error}");
            }

            newPools[index] = new RoomShuffleBag(uniqueRooms);
        }

        if (tutorialRoom != null && !tutorialRoom.TryValidate(out string tutorialError))
            return ConfigurationError($"Tutorial room {tutorialRoom.name}. {tutorialError}");

        pools = newPools;
        return true;
    }

    private bool ConfigurationError(string message)
    {
        if (player != null)
            StopGameplay();
        if (music != null)
            music.StopMusic();
        State = RunState.ConfigurationError;
        Debug.LogError(message, this);
        return false;
    }
}
