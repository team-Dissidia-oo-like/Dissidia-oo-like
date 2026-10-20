using System;
using System.Collections.Generic;
using UnityEngine;

// 使用者が特定のバフをまとっているときだけ、攻撃回数と再生するstateを差し替えるアビリティ
// (例: 青龍の加護中の疾風斬り、濡烏の加護中の水刃)。
// 攻撃回数とstate名は同じ組で持ち、同じ条件で両方を差し替える(片方だけ変わってOnHitの数がずれないようにするため)
[CreateAssetMenu(fileName = "BuffConditionalAbilityData", menuName = "Scriptable Objects/Ability/BuffConditionalAbilityDataAsset")]
public class BuffConditionalAbilityDataAsset : AbilityDataAsset
{
    [Serializable]
    public struct BuffCondition
    {
        // 使用者がこのバフをまとっているときに、この組を使う
        public BuffDataAsset RequiredBuff;
        // このバフ中の攻撃回数
        public int AttackCount;
        // このバフ中に再生するstate名。AttackCountと同じ数のOnHitを置いたstateを指定する
        public string MotionStateName;
        // このバフ中のアビリティ選択での表示名(例: 疾風斬り+)。空ならパネルを裏返さない
        public string EnhancedName;
    }

    // 先頭から調べ、最初に当てはまった組を使う。どれも当てはまらなければ土台のAttackCount/MotionStateName
    public List<BuffCondition> Conditions = new();

    public override int CalculateAttackCount(IAbilityContext context)
    {
        return TryFindCondition(context, out var condition) ? condition.AttackCount : AttackCount;
    }

    public override string ResolveMotionStateName(IAbilityContext context)
    {
        if (!TryFindCondition(context, out var condition)) return MotionStateName;

        if (string.IsNullOrEmpty(condition.MotionStateName))
        {
            // 攻撃回数だけ差し替わり、OnHitの数が合わない土台のstateを再生することになる
            Debug.LogWarning($"{nameof(BuffConditionalAbilityDataAsset)}({name}): {condition.RequiredBuff.name}の組のMotionStateNameが未設定です。土台のMotionStateName({MotionStateName})を使います。");
            return MotionStateName;
        }
        return condition.MotionStateName;
    }

    // 当てはまった組のEnhancedName。組が無い、または組のEnhancedNameが空なら変化なし(null)
    public override string ResolveEnhancedName(IAbilityContext context)
    {
        if (!TryFindCondition(context, out var condition)) return null;
        return string.IsNullOrEmpty(condition.EnhancedName) ? null : condition.EnhancedName;
    }

    // 使用者がまとっているバフに当てはまる最初の組を探す。設定の入れ忘れ(Conditions・RequiredBuffがnull)は警告して無視する
    bool TryFindCondition(IAbilityContext context, out BuffCondition found)
    {
        found = default;
        if (Conditions == null)
        {
            Debug.LogWarning($"{nameof(BuffConditionalAbilityDataAsset)}({name}): Conditionsがnullです。組が無いものとして土台の値を使います。");
            return false;
        }

        foreach (var condition in Conditions)
        {
            if (condition.RequiredBuff == null)
            {
                Debug.LogWarning($"{nameof(BuffConditionalAbilityDataAsset)}({name}): RequiredBuffが未設定の組があります。この組は無視します。");
                continue;
            }
            if (context.Self.HasBuff(condition.RequiredBuff.Id))
            {
                found = condition;
                return true;
            }
        }
        return false;
    }
}
