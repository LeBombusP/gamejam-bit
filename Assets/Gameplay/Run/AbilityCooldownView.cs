using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AbilityCooldownView : MonoBehaviour
{
    [SerializeField] private Loadout loadout;
    [SerializeField] private AbilitySlot slot;
    [SerializeField] private GameObject content;
    [SerializeField] private LayoutElement layout;
    [SerializeField] private Image icon;
    [SerializeField] private Image remainingFill;
    [SerializeField] private TMP_Text chargeCount;
    [SerializeField, Range(0f, 1f)] private float emptyIconAlpha = 0.35f;

    private void LateUpdate()
    {
        var (charges, maxCharges, remainingSeconds, rechargeSeconds) = loadout.GetCooldownStatus(slot);
        bool coolingDown = charges < maxCharges && rechargeSeconds > 0f;
        layout.ignoreLayout = !coolingDown;
        if (content.activeSelf != coolingDown)
            content.SetActive(coolingDown);

        if (!coolingDown)
            return;

        icon.sprite = loadout.GetEquippedCard(slot).Icon;
        icon.color = new Color(1f, 1f, 1f, charges > 0 ? 1f : emptyIconAlpha);
        remainingFill.fillAmount = remainingSeconds / rechargeSeconds;
        chargeCount.gameObject.SetActive(maxCharges > 1);
        chargeCount.text = charges.ToString();
    }
}
