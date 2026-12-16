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
        // この段階で再生するstate名。AttackCountと同じ数のOnHitを置いたstateを指定する
        public string MotionStateName;
        // この段階のアビリティ選択での表示名(例: 薙ぎ払い+)。空ならパネルを裏返さない
        public string EnhancedName;
    }

    public SpecialParameterDataAsset Voltage;
    public Tier[] Tiers;

    public override int CalculateAttackCount(IAbilityContext context)
    {
        return TryFindTier(context, out var tier) ? tier.AttackCount : AttackCount;
    }

    // 選ばれた段階のstate名。どの段階も満たさなければ土台のMotionStateName
    public override string ResolveMotionStateName(IAbilityContext context)
    {
        if (!TryFindTier(context, out var tier)) return MotionStateName;

        if (string.IsNullOrEmpty(tier.MotionStateName))
        {
            // 攻撃回数だけ段階の値になり、OnHitの数が合わない土台のstateを再生することになる
            Debug.LogWarning($"{nameof(VoltageTieredAbilityDataAsset)}({name}): MinVoltage {tier.MinVoltage}の段階のMotionStateNameが未設定です。土台のMotionStateName({MotionStateName})を使います。");
            return MotionStateName;
        }
        return tier.MotionStateName;
    }

    // 選ばれた段階のEnhancedName。どの段階も満たさない、または段階のEnhancedNameが空なら変化なし(null)
    public override string ResolveEnhancedName(IAbilityContext context)
    {
        if (!TryFindTier(context, out var tier)) return null;
        return string.IsNullOrEmpty(tier.EnhancedName) ? null : tier.EnhancedName;
    }

    // ボルテージがMinVoltage以上の段階のうち、配列上で最後のものを選ぶ
    bool TryFindTier(IAbilityContext context, out Tier found)
    {
        found = default;
        if (Tiers == null) return false;

        int voltage = context.GetSelfSpecialParameterValue(Voltage);
        bool isFound = false;
        foreach (var tier in Tiers)
        {
            if (voltage >= tier.MinVoltage)
            {
                found = tier;
                isFound = true;
            }
        }
        return isFound;
    }
}
