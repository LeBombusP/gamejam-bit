using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
public sealed class GameplayDebugMenu : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private RunCoordinator run;
    [SerializeField, FormerlySerializedAs("time")] private TimeManager timeBar;
    [SerializeField] private Loadout loadout;
    [SerializeField] private PlayerCombat combat;
    [SerializeField] private CardChoiceMenu cardChoice;
    [SerializeField] private GameObject panel;
    [SerializeField] private Toggle godMode;
    [SerializeField] private Transform slotRowTemplate;
    [SerializeField] private Button cardButtonTemplate;
    [SerializeField] private Button killEnemies;
    [SerializeField] private Button addTime;
    [SerializeField] private Button refillAbilities;
    [SerializeField] private Button restartRun;
    [SerializeField] private Button resume;
    [SerializeField] private TMP_Text status;
    [SerializeField, Min(0f)] private float addedTimeSeconds = 10f;
    [SerializeField] private Color equippedColor = new(0.35f, 0.85f, 0.4f);

    private readonly List<(AbilityCard Card, Image Image)> cardButtons = new();
    private InputActionMap debugInput;
    private InputAction toggleMenuInput;

    private void Awake()
    {
        debugInput = Instantiate(inputActions).FindActionMap("Debug", true);
        toggleMenuInput = debugInput.FindAction("ToggleMenu", true);
        godMode.onValueChanged.AddListener(enabled => combat.GodModeEnabled = enabled);
        killEnemies.onClick.AddListener(KillEnemies);
        addTime.onClick.AddListener(() => Apply(() => timeBar.AddSeconds(addedTimeSeconds)));
        refillAbilities.onClick.AddListener(() => Apply(loadout.RestoreAll));
        restartRun.onClick.AddListener(() =>
        {
            Close();
            run.RestartRun();
        });
        resume.onClick.AddListener(Close);
        CreateCardButtons();
    }

    private void OnEnable() => debugInput.Enable();

    private void OnDestroy() => Destroy(debugInput.asset);

    private void OnDisable()
    {
        debugInput.Disable();
        if (panel.activeSelf)
            Close();
    }

    private void Update()
    {
        if (panel.activeSelf && run.State != RunState.DebugPaused)
            panel.SetActive(false);

        if (!toggleMenuInput.WasPressedThisFrame())
            return;

        if (panel.activeSelf)
            Close();
        else if (run.TrySetDebugPaused(true))
        {
            Refresh();
            panel.SetActive(true);
        }
    }

    private void CreateCardButtons()
    {
        foreach (IGrouping<AbilitySlot, AbilityCard> slotCards in cardChoice.Cards.GroupBy(card => card.Slot))
        {
            Transform row = Instantiate(slotRowTemplate, slotRowTemplate.parent);
            row.gameObject.SetActive(true);
            row.GetComponentInChildren<TMP_Text>().text = slotCards.Key.ToString();
            foreach (AbilityCard card in slotCards)
            {
                Button button = Instantiate(cardButtonTemplate, row);
                button.gameObject.SetActive(true);
                button.GetComponentInChildren<TMP_Text>().text = card.DisplayName;
                button.onClick.AddListener(() => Apply(() => ToggleCard(card)));
                cardButtons.Add((card, button.image));
            }
        }
    }

    private void ToggleCard(AbilityCard card)
    {
        if (loadout.GetEquippedCard(card.Slot) == card)
            loadout.Unequip(card.Slot);
        else
            loadout.Equip(card);
    }

    private void KillEnemies()
    {
        foreach (EnemyTarget enemy in FindObjectsByType<EnemyTarget>())
            enemy.Die();

        Refresh();
    }

    private void Apply(Action action)
    {
        action();
        Refresh();
    }

    private void Close()
    {
        run.TrySetDebugPaused(false);
        panel.SetActive(false);
    }

    private void Refresh()
    {
        godMode.SetIsOnWithoutNotify(combat.GodModeEnabled);
        foreach (var (card, image) in cardButtons)
            image.color = loadout.GetEquippedCard(card.Slot) == card ? equippedColor : Color.white;

        var text = new StringBuilder(
            $"{run.Section}  ·  Room {run.RoomNumber}/{RunCoordinator.RoomsPerSection}  ·  {timeBar.RemainingSeconds:0.0}s  ·  drain {timeBar.DrainSecondsPerSecond:0.00}/s");
        foreach (AbilitySlot slot in Enum.GetValues(typeof(AbilitySlot)))
        {
            AbilityCard card = loadout.GetEquippedCard(slot);
            var (charges, maxCharges, remainingSeconds, _) = loadout.GetCooldownStatus(slot);
            text.Append($"\n{slot}: {(card != null ? card.DisplayName : "None")}");
            if (maxCharges > 0)
                text.Append($"  {charges}/{maxCharges}");
            if (charges < maxCharges)
                text.Append($"  {remainingSeconds:0.0}s");
        }

        status.text = text.ToString();
    }
}
