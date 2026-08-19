using System;
using UnityEngine;

// ボルテージの段階に応じて攻撃回数が変化するアビリティ(例: 薙ぎ払い、連続切り)
[CreateAssetMenu(fileName = "VoltageTieredAbilityData", menuName = "Scriptable Objects/Ability/VoltageTieredAbilityDataAsset")]
public class VoltageTieredAbilityDataAsset : AbilityDataAsset
{
    [Serializable]
    public struct Tier
    {
        public int MinVoltage;
        public int AttackCount;
    }

    public SpecialParameterDataAsset Voltage;
    public Tier[] Tiers;

    public override int CalculateAttackCount(IAbilityContext context)
    {
        int voltage = context.GetSelfSpecialParameterValue(Voltage);
        int result = AttackCount;
        foreach (var tier in Tiers)
        {
            if (voltage >= tier.MinVoltage)
            {
                result = tier.AttackCount;
            }
        }
        return result;
    }
}
