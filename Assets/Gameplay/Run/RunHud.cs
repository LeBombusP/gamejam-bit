using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

public sealed class RunHud : MonoBehaviour
{
    [SerializeField, FormerlySerializedAs("time")] private TimeManager timeBar;
    [SerializeField] private RectTransform baseFill;
    [SerializeField] private RectTransform reserveFill;
    [SerializeField] private RectTransform baseTrail;
    [SerializeField] private RectTransform reserveTrail;
    [SerializeField] private TMP_Text timer;
    [SerializeField] private TMP_Text multiplier;
    [SerializeField] private TMP_Text popupTemplate;
    [SerializeField] private PlayerController player;
    [SerializeField] private Loadout loadout;
    [SerializeField] private GameObject grappleOutOfRange;

    [Header("Bar Trail")]
    [SerializeField, Min(0f)] private float trailHoldSeconds = 0.4f;
    [SerializeField, Min(0.01f)] private float trailCatchUpSecondsPerSecond = 30f;

    [Header("Popups")]
    [SerializeField, Min(0.01f)] private float popupSeconds = 0.9f;
    [SerializeField] private Vector2 popupRiseDistance = new(0f, 20f);
    [SerializeField] private Vector2 popupStackOffset = new(0f, -18f);
    [SerializeField, Min(0f)] private float popupStartScale = 1.5f;
    [SerializeField] private Color gainColor = new(0.45f, 1f, 0.45f);
    [SerializeField] private Color lossColor = new(1f, 0.35f, 0.3f);

    private float trailSeconds;
    private float trailHoldRemainingSeconds;
    private int activePopupCount;

    private void OnEnable() => timeBar.Changed += ShowChange;

    private void OnDisable() => timeBar.Changed -= ShowChange;

    private void LateUpdate()
    {
        float remainingSeconds = timeBar.RemainingSeconds;
        trailHoldRemainingSeconds -= Time.deltaTime;
        if (trailHoldRemainingSeconds <= 0f)
            trailSeconds = Mathf.MoveTowards(trailSeconds, remainingSeconds, trailCatchUpSecondsPerSecond * Time.deltaTime);

        SetFills(baseFill, reserveFill, Mathf.Min(remainingSeconds, trailSeconds));
        SetFills(baseTrail, reserveTrail, Mathf.Max(remainingSeconds, trailSeconds));
        timer.SetText("{0:1}", remainingSeconds);

        float drainMultiplier = timeBar.DrainMultiplier;
        bool showMultiplier = !Mathf.Approximately(drainMultiplier, 1f);
        if (multiplier.gameObject.activeSelf != showMultiplier)
            multiplier.gameObject.SetActive(showMultiplier);
        if (showMultiplier)
            multiplier.SetText("x{0:2}", drainMultiplier);

        bool showGrappleOutOfRange = loadout.GetEquippedCard(AbilitySlot.Movement) is GrappleAbility grapple &&
                                     !player.IsGrappling && !player.CanGrapple(grapple);
        if (grappleOutOfRange.activeSelf != showGrappleOutOfRange)
            grappleOutOfRange.SetActive(showGrappleOutOfRange);
    }

    private void SetFills(RectTransform fill, RectTransform reserve, float seconds)
    {
        float capacity = seconds / timeBar.NominalCapacitySeconds;
        SetFill(fill, capacity);
        SetFill(reserve, capacity - 1f);
    }

    private static void SetFill(RectTransform fill, float fraction) => fill.anchorMax = new Vector2(1f, Mathf.Clamp01(fraction));

    private void ShowChange(float changeSeconds)
    {
        trailHoldRemainingSeconds = trailHoldSeconds;
        StartCoroutine(AnimatePopup(changeSeconds));
    }

    private IEnumerator AnimatePopup(float changeSeconds)
    {
        TMP_Text popup = Instantiate(popupTemplate, popupTemplate.transform.parent);
        popup.gameObject.SetActive(true);
        popup.SetText(changeSeconds > 0f ? "+{0:1}" : "{0:1}", changeSeconds);
        Color color = changeSeconds > 0f ? gainColor : lossColor;
        RectTransform rect = popup.rectTransform;
        Vector2 startPosition = rect.anchoredPosition + popupStackOffset * activePopupCount++;
        for (float elapsedSeconds = 0f; elapsedSeconds < popupSeconds; elapsedSeconds += Time.deltaTime)
        {
            float progress = elapsedSeconds / popupSeconds;
            float easedProgress = 1f - (1f - progress) * (1f - progress);
            rect.anchoredPosition = startPosition + popupRiseDistance * easedProgress;
            rect.localScale = Vector3.one * Mathf.Lerp(popupStartScale, 1f, Mathf.Min(1f, progress * 4f));
            popup.color = new Color(color.r, color.g, color.b, color.a * (1f - progress * progress));
            yield return null;
        }

        activePopupCount--;
        Destroy(popup.gameObject);
    }
}
