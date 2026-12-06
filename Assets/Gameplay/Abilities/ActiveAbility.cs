using UnityEngine;

public enum AbilityPaymentTiming
{
    Activation,
    Recharge
}

public abstract class ActiveAbility : AbilityCard
{
    [SerializeField, Min(1)] private int charges = 1;
    [SerializeField, Min(0f)] private float rechargeSeconds = 1f;
    [SerializeField, Range(0f, 100f)] private float timeCostPercent = 5f;
    [SerializeField] private AbilityPaymentTiming payOn;

    public int Charges => charges;
    public float RechargeSeconds => rechargeSeconds;
    public float TimeCostPercent => timeCostPercent;
    public AbilityPaymentTiming PayOn => payOn;

    public float CostSeconds(float nominalCapacitySeconds) => nominalCapacitySeconds * timeCostPercent / 100f;

    public override string DescribeCost(float nominalCapacitySeconds) =>
        $"-{CostSeconds(nominalCapacitySeconds):0.##}s per {(payOn == AbilityPaymentTiming.Activation ? "use" : "recharge")}";

    public abstract bool TryActivate(PlayerController player);
}
