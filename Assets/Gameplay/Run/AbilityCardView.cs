using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AbilityCardView : MonoBehaviour
{
    [SerializeField] private Image frame;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;
    [SerializeField] private Color emptyColor = new(0.35f, 0.35f, 0.35f);
    [SerializeField] private string emptyTitle = "Empty";
    [SerializeField] private Color costColor = new(1f, 0.84f, 0.25f);

    public void Show(AbilityCard card, Sprite frameSprite, Color tint, float nominalCapacitySeconds)
    {
        bool empty = card == null;
        frame.sprite = frameSprite;
        frame.color = empty ? emptyColor : tint;
        title.text = empty ? emptyTitle : card.DisplayName;
        description.text = empty ? string.Empty
            : $"{card.Description}\n<color=#{ColorUtility.ToHtmlStringRGBA(costColor)}>{card.DescribeCost(nominalCapacitySeconds)}</color>";
        icon.sprite = empty ? null : card.Icon;
        icon.enabled = !empty;
    }

    public void Burn(Material material, float progress)
    {
        frame.material = material;
        icon.material = material;
        float textAlpha = 1f - Mathf.Clamp01(progress * 2f);
        title.alpha = textAlpha;
        description.alpha = textAlpha;
    }
}
