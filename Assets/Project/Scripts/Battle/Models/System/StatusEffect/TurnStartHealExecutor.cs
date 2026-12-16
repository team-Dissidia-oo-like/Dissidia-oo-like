using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 手番のキャラに付いた風の恵みから、手番の最初の回復の要求(AbilityMotionRequest)を作る。
// 要求は効果ごとに1つで、付いた順(AppliedOrder順)に並べる。BattleLoopがこれをトラップの後に1つずつAbilityMotionStateに渡し、
// 演出の終わりを待つ(トラップと同じ経路。D-159)。HPへの反映は通常のアビリティと同じく、NotifyHitの時点で行われる。
// 要求のステート名は空で、行為者は風の恵みを付与したキャラ。演出のプレハブは無く、Viewは決まった秒数の後に当たりと終了を通知する。
public static class TurnStartHealExecutor
{
    public static IReadOnlyList<AbilityMotionRequest> CreateRequests(CharacterStatus actor, StatusEffectManager statusEffectManager)
    {
        var requests = new List<AbilityMotionRequest>();
        if (!actor.IsAlive) return requests;

        var heals = statusEffectManager.GetActiveEffects(actor.Id)
            .Where(e => e.Asset is TurnStartHealBuffDataAsset)
            .OrderBy(e => e.AppliedOrder)
            .ToList();

        foreach (var active in heals)
        {
            var heal = (TurnStartHealBuffDataAsset)active.Asset;
            var source = active.Source;
            // 付与したキャラがいないと回復量を計算できない。アビリティ以外の経路で付けたときに起きる
            if (source == null)
            {
                Debug.LogWarning($"{nameof(TurnStartHealExecutor)}: {heal.Name} に付与したキャラ(Source)が無いため回復しません。TryApplyに付与したキャラを渡してください。");
                continue;
            }

            // 付与したキャラが倒れていても、そのときの能力値で回復する(D-160)。HPが満タンでも要求は作る(量は計算値のまま)
            var amount = heal.CalculateHealAmount(source);
            if (amount <= 0) continue;

            var hits = new List<AbilityHit> { new AbilityHit(new List<AbilityHitTargetDamage> { new AbilityHitTargetDamage(actor, amount, isHeal: true) }) };
            // 属性・攻撃種別は回復の要求では参照されない(HPストッパーの解除判定は回復ヒットを見ない)
            requests.Add(new AbilityMotionRequest(source.Id, heal.Name, string.Empty, hits, AttributeType.None, AttackType.Melee, actor));
        }
        return requests;
    }
}
