using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 手番のキャラに付いたトラップから、発動の要求(AbilityMotionRequest)を作る。
// 要求はトラップごとに1つで、付いた順(AppliedOrder順)に並べる。BattleLoopがこれを1つずつAbilityMotionStateに渡し、
// 演出の終わりを待つ(D-159)。HPへの反映は通常のアビリティと同じく、NotifyHitの時点で行われる。
// 要求のステート名は空で、行為者はトラップを付与したキャラ。Viewは行為者のモーションの代わりにEffectPrefabを出す。
public static class TrapExecutor
{
    public static IReadOnlyList<AbilityMotionRequest> CreateRequests(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, StatusEffectManager statusEffectManager)
    {
        var requests = new List<AbilityMotionRequest>();
        // 対象の被ダメージ軽減(D-198)。1ヒットで解除される軽減(気合)は、先に発動するトラップの最初のヒットだけに使う。
        // 要求は手番の最初にまとめて作るので、使ったものはここで数え、外すのはHP反映(NotifyHit)の時点
        var usedReductions = new HashSet<ActiveStatusEffect>();
        var traps = statusEffectManager.GetActiveEffects(actor.Id)
            .Where(e => e.Asset is TrapDebuffDataAsset)
            .OrderBy(e => e.AppliedOrder)
            .ToList();

        foreach (var active in traps)
        {
            var trap = (TrapDebuffDataAsset)active.Asset;
            var source = active.Source;
            // 付与したキャラがいないと威力を計算できない。アビリティ以外の経路で付けたときに起きる
            if (source == null)
            {
                Debug.LogWarning($"{nameof(TrapExecutor)}: {trap.Name} に付与したキャラ(Source)が無いため発動しません。TryApplyに付与したキャラを渡してください。");
                continue;
            }
            if (trap.BaseAbility == null)
            {
                Debug.LogWarning($"{nameof(TrapExecutor)}: {trap.Name} に元のアビリティ(BaseAbility)が設定されていないため発動しません。");
                continue;
            }

            var targets = ResolveTargets(trap.Scope, actor, characters);
            if (targets.Count == 0) continue;

            var ability = trap.BaseAbility;
            var hits = new List<AbilityHit>();
            for (var i = 0; i < trap.AttackCount; i++)
            {
                // 付与したキャラが倒れていても、そのときの能力値で発動する(D-160)
                var targetDamages = targets
                    .Select(t => CreateTargetDamage(trap, source, t, statusEffectManager, usedReductions))
                    .ToList();
                hits.Add(new AbilityHit(targetDamages));
            }

            requests.Add(new AbilityMotionRequest(source.Id, trap.Name, string.Empty, hits, ability.Attribute, ability.AttackType, actor, trap.EffectPrefab));
        }
        return requests;
    }

    // 元のアビリティの1発分(AbilityExecutorと同じ式。対象の被ダメージ軽減も掛ける)に倍率を掛け、最後に丸める
    static AbilityHitTargetDamage CreateTargetDamage(
        TrapDebuffDataAsset trap, CharacterStatus source, CharacterStatus target, StatusEffectManager statusEffectManager, ISet<ActiveStatusEffect> usedReductions)
    {
        var ability = trap.BaseAbility;
        var taken = statusEffectManager.ResolveDamageTaken(target.Id, usedReductions);
        var damage = AbilityExecutor.CalculateDamagePerHit(ability.Power, source, target, ability.AttackType, ability.Attribute, taken.Multiplier) * trap.PowerMultiplier;
        return new AbilityHitTargetDamage(target, (int)Math.Round(damage), onLanded: AbilityExecutor.CreateConsumeAction(statusEffectManager, target, taken));
    }

    static List<CharacterStatus> ResolveTargets(TrapScope scope, CharacterStatus actor, IReadOnlyList<CharacterStatus> characters) =>
        scope == TrapScope.Self
            ? (actor.IsAlive ? new List<CharacterStatus> { actor } : new List<CharacterStatus>())
            : characters.Where(c => c.Team == actor.Team && c.IsAlive).ToList();
}
