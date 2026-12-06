using UnityEngine;

public enum AbilitySlot
{
    Movement,
    Combat,
    Perk
}

public abstract class AbilityCard : ScriptableObject
{
    [SerializeField] private string displayName;
    [SerializeField, TextArea] private string description;
    [SerializeField] private Sprite icon;

    public abstract AbilitySlot Slot { get; }
    public string DisplayName => displayName;
    public string Description => description;
    public Sprite Icon => icon;

    public abstract string DescribeCost(float nominalCapacitySeconds);
}
