using System;
using UnityEngine;

public enum PerkStat
{
    ParryWindowSeconds,
    ParryTimeBonusSeconds,
    ExtraHits,
    SwordReachMeters,
    ExtraHitRechargeSeconds
}

public enum PerkModifierMode
{
    Add,
    Multiply
}

[Serializable]
public struct PerkModifier
{
    [SerializeField] private PerkStat stat;
    [SerializeField] private PerkModifierMode mode;
    [SerializeField] private float value;

    public PerkStat Stat => stat;

    public float Apply(float baseValue) => mode == PerkModifierMode.Add ? baseValue + value : baseValue * value;
}
