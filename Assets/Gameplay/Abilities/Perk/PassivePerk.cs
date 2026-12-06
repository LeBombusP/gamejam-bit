using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Passive Perk")]
public class PassivePerk : AbilityCard
{
    [SerializeField] private PerkModifier[] modifiers;
    [SerializeField, Min(1f)] private float timeMultiplier = 1.1f;

    public sealed override AbilitySlot Slot => AbilitySlot.Perk;
    public float TimeMultiplier => timeMultiplier;

    public sealed override string DescribeCost(float nominalCapacitySeconds) => $"Time x{timeMultiplier:0.##} while equipped";

    public float Modify(PerkStat stat, float baseValue)
    {
        foreach (PerkModifier modifier in modifiers)
            if (modifier.Stat == stat)
                baseValue = modifier.Apply(baseValue);

        return baseValue;
    }
}
