using System;
using System.Collections.Generic;
using UnityEngine;

// 使用者がまとっているバフに応じて、まるごと別のアビリティにすり替わるアビリティ(例: 憑依斬→憑依斬(濡鳥)/憑依斬(青龍))。
// 攻撃回数・属性・対象・付与するバフ/デバフ・モーションがすべて違うため、BuffConditionalAbilityDataAssetのような
// 一部の値の差し替えではなく、すり替わり先のアビリティ(Variants[].Ability)をそのまま使う。
// すり替わり先が無いとき(どのバフもまとっていない)は使えない。自身のPower・Target等は使われない
[CreateAssetMenu(fileName = "BuffVariantAbilityData", menuName = "Scriptable Objects/Ability/BuffVariantAbilityDataAsset")]
public class BuffVariantAbilityDataAsset : AbilityDataAsset
{
    [Serializable]
    public struct Variant
    {
        // 使用者がこのバフをまとっているときに、この組のアビリティにすり替わる
        public BuffDataAsset RequiredBuff;
        // すり替わり先のアビリティ
        public AbilityDataAsset Ability;
    }

    // 先頭から調べ、最初に当てはまった組を使う
    public List<Variant> Variants = new();

    public override AbilityDataAsset ResolveVariant(IAbilityContext context)
    {
        return TryFindVariant(context, out var variant) ? variant.Ability : this;
    }

    // すり替わり先があり、かつそのアビリティが使えるときだけ使える
    public override bool IsUsable(IAbilityContext context)
    {
        // チャージは一覧に並ぶこのアビリティで数える(すり替わり先は0。D-263)
        return IsCharged(context) && TryFindVariant(context, out var variant) && variant.Ability.IsUsable(context);
    }

    // すり替わり先の名前を、パネルを裏返した後の表示名にする
    public override string ResolveEnhancedName(IAbilityContext context)
    {
        return TryFindVariant(context, out var variant) ? variant.Ability.Name : null;
    }

    // 使用者がまとっているバフに当てはまる最初の組を探す。設定の入れ忘れ(RequiredBuff・Abilityがnull)は警告して無視する
    bool TryFindVariant(IAbilityContext context, out Variant found)
    {
        found = default;
        if (Variants == null) return false;

        foreach (var variant in Variants)
        {
            if (variant.RequiredBuff == null || variant.Ability == null)
            {
                Debug.LogWarning($"{nameof(BuffVariantAbilityDataAsset)}({name}): RequiredBuffかAbilityが未設定の組があります。この組は無視します。");
                continue;
            }
            if (context.Self.HasBuff(variant.RequiredBuff.Id))
            {
                found = variant;
                return true;
            }
        }
        return false;
    }
}
