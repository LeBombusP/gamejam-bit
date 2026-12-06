using UnityEngine;

public sealed class Loadout : MonoBehaviour
{
    private class Charges
    {
        public readonly int Maximum;
        public readonly float RechargeSeconds;

        public Charges(int maximum, float rechargeSeconds)
        {
            Maximum = maximum;
            RechargeSeconds = rechargeSeconds;
            Count = maximum;
        }

        public int Count { get; private set; }
        public float RemainingSeconds { get; private set; }

        public void Use()
        {
            if (Count == Maximum)
                RemainingSeconds = RechargeSeconds;

            Count--;
        }

        public int Advance(float deltaSeconds)
        {
            int restored = 0;
            while (Count < Maximum)
            {
                if (RemainingSeconds > deltaSeconds)
                {
                    RemainingSeconds -= deltaSeconds;
                    break;
                }

                deltaSeconds -= RemainingSeconds;
                Count++;
                restored++;
                RemainingSeconds = Count < Maximum ? RechargeSeconds : 0f;
            }

            return restored;
        }

        public void Refill()
        {
            Count = Maximum;
            RemainingSeconds = 0f;
        }
    }

    private sealed class ActiveState : Charges
    {
        public readonly ActiveAbility Ability;

        public ActiveState(ActiveAbility ability) : base(ability.Charges, ability.RechargeSeconds) => Ability = ability;
    }

    [SerializeField] private DashAbility startingDash;

    private PlayerController player;
    private ActiveState movement;
    private ActiveState combat;
    private PassivePerk perk;
    private Charges extraHits;
    private BuffetAbility buffet;

    public TimeManager TimeBar { get; set; }
    internal bool BuffetActive => buffet != null;
    internal float SpeedMultiplier => BuffetActive ? buffet.SpeedMultiplier : 1f;
    internal float AttackSpeedMultiplier => BuffetActive ? buffet.AttackSpeedMultiplier : 1f;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        ResetForNewRun();
    }

    public AbilityCard GetEquippedCard(AbilitySlot slot) => slot switch
    {
        AbilitySlot.Movement => movement?.Ability,
        AbilitySlot.Combat => combat?.Ability,
        AbilitySlot.Perk => perk,
        _ => null
    };

    public (int Charges, int MaxCharges, float RemainingSeconds, float RechargeSeconds) GetCooldownStatus(AbilitySlot slot)
    {
        Charges charges = slot == AbilitySlot.Perk ? extraHits : GetActiveState(slot);
        return charges == null
            ? default
            : (charges.Count, charges.Maximum, charges.RemainingSeconds, charges.RechargeSeconds);
    }

    public void Equip(AbilityCard card)
    {
        switch (card)
        {
            case ActiveAbility ability when ability.Slot == AbilitySlot.Movement:
                movement = new ActiveState(ability);
                break;
            case ActiveAbility ability when ability.Slot == AbilitySlot.Combat:
                combat = new ActiveState(ability);
                break;
            case PassivePerk passivePerk:
                perk = passivePerk;
                RefreshPerkAfterSection();
                break;
        }
    }

    internal void Unequip(AbilitySlot slot)
    {
        switch (slot)
        {
            case AbilitySlot.Movement:
                movement = null;
                player.CancelMovementAbility();
                break;
            case AbilitySlot.Combat:
                combat = null;
                break;
            case AbilitySlot.Perk:
                perk = null;
                RefreshPerkAfterSection();
                break;
        }
    }

    public float Modify(PerkStat stat, float baseValue) => perk != null ? perk.Modify(stat, baseValue) : baseValue;

    public void RefreshPerkAfterSection() =>
        extraHits = new Charges(Mathf.RoundToInt(Modify(PerkStat.ExtraHits, 0f)), Modify(PerkStat.ExtraHitRechargeSeconds, 0f));

    public void ResetForNewRun()
    {
        movement = startingDash != null ? new ActiveState(startingDash) : null;
        combat = null;
        perk = null;
        RefreshPerkAfterSection();
    }

    internal void RestoreAll()
    {
        movement?.Refill();
        combat?.Refill();
        RefreshPerkAfterSection();
    }

    internal bool TryAbsorbHit()
    {
        if (extraHits.Count == 0)
            return false;

        extraHits.Use();
        return true;
    }

    internal bool TryActivate(AbilitySlot slot)
    {
        ActiveState state = GetActiveState(slot);
        if (!player.GameplayInputEnabled || state == null || state.Count == 0 || !state.Ability.TryActivate(player))
            return false;

        state.Use();
        Pay(state.Ability, AbilityPaymentTiming.Activation);
        return true;
    }

    internal void StartBuffet(BuffetAbility ability) => buffet = ability;

    internal void EndBuffet() => buffet = null;

    internal void OnParried() => TimeBar?.AddSeconds(Modify(PerkStat.ParryTimeBonusSeconds, 0f));

    private void LateUpdate() =>
        TimeBar?.SetTimeMultiplier((perk != null ? perk.TimeMultiplier : 1f) * (BuffetActive ? buffet.TimeMultiplier : 1f));

    internal void Advance(float deltaSeconds)
    {
        if (!player.GameplayInputEnabled)
            return;

        Advance(movement, deltaSeconds);
        Advance(combat, deltaSeconds);
        extraHits.Advance(deltaSeconds);
    }

    private void Advance(ActiveState state, float deltaSeconds)
    {
        if (state == null)
            return;

        for (int restored = state.Advance(deltaSeconds); restored > 0; restored--)
            Pay(state.Ability, AbilityPaymentTiming.Recharge);
    }

    private void Pay(ActiveAbility ability, AbilityPaymentTiming timing)
    {
        if (ability.PayOn == timing && ability.TimeCostPercent > 0f && TimeBar != null)
            TimeBar.RemoveSeconds(ability.CostSeconds(TimeBar.NominalCapacitySeconds));
    }

    private ActiveState GetActiveState(AbilitySlot slot) => slot switch
    {
        AbilitySlot.Movement => movement,
        AbilitySlot.Combat => combat,
        _ => null
    };
}
