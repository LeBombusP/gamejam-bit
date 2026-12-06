using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CardChoiceMenu : MonoBehaviour
{
    [Serializable]
    private struct Category
    {
        public AbilitySlot slot;
        public Sprite frame;
        public Color particleColor;
        public Sprite portrait;
        public AbilityCard[] cards;
    }

    [Serializable]
    private struct Conversation
    {
        [TextArea] public string[] lines;
    }

    [SerializeField] private Category[] categories;
    [SerializeField] private AbilityCardView[] offeredViews;
    [SerializeField] private AbilityCardView currentView;
    [SerializeField] private Color currentTint = new(1f, 1f, 1f, 0.35f);
    [SerializeField] private TMP_Text currentLabel;
    [SerializeField] private TMP_Text dialogue;
    [SerializeField] private Image portrait;
    [SerializeField, Tooltip("One conversation per card choice screen, in run order.")]
    private Conversation[] conversations;
    [SerializeField, Min(0.1f)] private float lineSeconds = 3f;
    [SerializeField, Min(1f)] private float charactersPerSecond = 40f;
    [SerializeField] private Canvas hud;
    [SerializeField] private Image background;
    [SerializeField] private Material burnMaterial;
    [SerializeField] private AudioManager audioManager;
    [SerializeField, Min(0.01f)] private float levelSeconds = 0.35f;
    [SerializeField, Min(0.01f)] private float lowerSeconds = 1.2f;
    [SerializeField] private float raiseDistance = 60f;
    [SerializeField] private float lowerDistance = 140f;

    private static readonly int BurnProperty = Shader.PropertyToID("_Burn");
    private static readonly int ParticleColorProperty = Shader.PropertyToID("_EmberColor");
    private Material burn;
    private int conversationIndex;

    private void Awake()
    {
        burn = new Material(burnMaterial);
        background.material = new Material(background.material);
    }

    private void OnEnable() => hud.enabled = false;

    private void OnDisable()
    {
        if (hud != null)
            hud.enabled = true;
    }

    internal bool HasAvailableCard(AbilitySlot slot, Loadout loadout)
    {
        AbilityCard equipped = loadout.GetEquippedCard(slot);
        return Array.Exists(GetCategory(slot).cards ?? Array.Empty<AbilityCard>(), card => card != null && card != equipped);
    }

    internal void ResetForNewRun() => conversationIndex = 0;

    public IEnumerable<AbilityCard> Cards => categories.SelectMany(category => category.cards).Where(card => card != null);

    public IEnumerator Choose(AbilitySlot slot, Loadout loadout)
    {
        Category category = GetCategory(slot);
        AbilityCard equipped = loadout.GetEquippedCard(slot);
        var remaining = new List<AbilityCard>(category.cards ?? Array.Empty<AbilityCard>());
        remaining.RemoveAll(card => card == null || card == equipped);
        if (remaining.Count == 0)
            yield break;

        AbilityCard picked = null;
        AbilityCardView pickedView = null;
        float nominalCapacitySeconds = loadout.TimeBar.NominalCapacitySeconds;
        currentView.Show(equipped, category.frame, currentTint, nominalCapacitySeconds);
        currentLabel.alpha = 1f;
        dialogue.alpha = 1f;
        background.material.SetColor(ParticleColorProperty, category.particleColor);
        currentLabel.text = $"Current {slot.ToString().ToLowerInvariant()}";
        foreach (AbilityCardView view in offeredViews)
        {
            view.gameObject.SetActive(remaining.Count > 0);
            if (remaining.Count == 0)
                continue;

            AbilityCard offered = remaining[UnityEngine.Random.Range(0, remaining.Count)];
            remaining.Remove(offered);
            view.Show(offered, category.frame, Color.white, nominalCapacitySeconds);
            view.GetComponent<Button>().onClick.AddListener(() => (picked, pickedView) = (offered, view));
        }

        gameObject.SetActive(true);
        string[] lines = conversationIndex < conversations.Length ? conversations[conversationIndex].lines : Array.Empty<string>();
        conversationIndex++;
        portrait.sprite = category.portrait;
        portrait.enabled = lines.Length > 0 && category.portrait != null;
        portrait.color = Color.white;
        Coroutine talking = StartCoroutine(DialogueTyping.Play(dialogue, lines, lineSeconds, charactersPerSecond, true));
        yield return new WaitUntil(() => picked != null);
        if (talking != null)
            StopCoroutine(talking);
        foreach (AbilityCardView view in offeredViews)
            view.GetComponent<Button>().onClick.RemoveAllListeners();

        loadout.Equip(picked);
        audioManager.PlayCardConfirmation();
        yield return PlayPick(pickedView);
        gameObject.SetActive(false);
    }

    private IEnumerator PlayPick(AbilityCardView pickedView)
    {
        AbilityCardView[] lowered = offeredViews.Where(view => view != pickedView && view.gameObject.activeSelf).Append(currentView).ToArray();
        RectTransform[] cards = lowered.Append(pickedView).Select(view => (RectTransform)view.transform).ToArray();
        Vector2[] restingPositions = cards.Select(card => card.anchoredPosition).ToArray();
        float level = restingPositions.Take(lowered.Length).Min(position => position.y);
        float totalSeconds = levelSeconds + lowerSeconds;
        bool burnStarted = false;
        for (float elapsed = 0f; elapsed < totalSeconds; elapsed += Time.deltaTime)
        {
            if (!burnStarted && elapsed >= levelSeconds)
            {
                burnStarted = true;
                audioManager.PlayCardBurn();
            }

            float levelProgress = Mathf.SmoothStep(0f, 1f, elapsed / levelSeconds);
            float lowerProgress = Mathf.SmoothStep(0f, 1f, (elapsed - levelSeconds) / lowerSeconds);
            for (int index = 0; index < lowered.Length; index++)
            {
                Vector2 resting = restingPositions[index];
                cards[index].anchoredPosition = new Vector2(resting.x, Mathf.Lerp(resting.y, level, levelProgress) - lowerDistance * lowerProgress);
            }

            cards[^1].anchoredPosition = restingPositions[^1] + Vector2.up * raiseDistance * Mathf.SmoothStep(0f, 1f, elapsed / totalSeconds);
            burn.SetFloat(BurnProperty, lowerProgress);
            foreach (AbilityCardView view in lowered)
                view.Burn(burn, lowerProgress);
            currentLabel.alpha = 1f - lowerProgress;
            dialogue.alpha = 1f - levelProgress;
            portrait.color = new Color(1f, 1f, 1f, 1f - levelProgress);
            yield return null;
        }

        for (int index = 0; index < cards.Length; index++)
            cards[index].anchoredPosition = restingPositions[index];
        foreach (AbilityCardView view in lowered)
            view.Burn(null, 0f);
    }

    private Category GetCategory(AbilitySlot slot) => Array.Find(categories, candidate => candidate.slot == slot);
}
