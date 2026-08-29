using System;
using System.Collections.Generic;
using System.Linq;

// アビリティ+使用者+対象候補一覧を受け取り、対象解決→ダメージ計算→HP反映→
// バフ・デバフ付与→ApplyAdditionalEffect呼び出し→AbilityMotionState.RequestMotion呼び出しまでを行う実行エンジン。
// ダメージ計算・HP反映は即座に確定させ、モーション再生(見た目の表示演出)は
// AbilityMotionStateを介してView側に委ねる。
// Single/SingleAllyの対象はselectedTargetで受け取る。未指定(null)の場合は
// 選択UI/AIが無い手番(現状は敵)向けに、暫定的に対象候補の先頭(0番目)を選ぶ。
public static class AbilityExecutor
{
    public static void Execute(
        AbilityDataAsset ability,
        CharacterStatus user,
        IReadOnlyList<CharacterStatus> characters,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager,
        TurnOrderCalculator turnOrderCalculator,
        AbilityMotionState abilityMotionState,
        CharacterStatus selectedTarget = null)
    {
        var context = new AbilityContext(user, characters, statusEffectManager, specialParameterManager);
        var targets = ResolveTargets(ability.Target, user, characters, selectedTarget);
        var attackCount = ability.CalculateAttackCount(context);
        var powerPerHit = ability.CalculatePower(context);

        // TriggeredBuffs/TriggeredDebuffsはCreateAssetMenuで新規作成した直後や
        // ScriptableObject.CreateInstance直後は未設定(null)のことがあるため、
        // 空配列として扱う
        foreach (var buff in ability.TriggeredBuffs ?? Array.Empty<BuffDataAsset>())
        {
            statusEffectManager.TryApply(user.Id, buff);
        }

        // モーション再生中の表示演出用に、ヒットごとのダメージ(全対象合算)を記録する。
        // 威力計算は将来的に乱数が入り毎回変動しうるため、1発あたりの値をまとめて算出せず、
        // ヒットごとにCalculateDamagePerHitを都度呼び出す
        var damagePerHit = new int[attackCount];

        foreach (var target in targets)
        {
            var totalDamage = 0;
            for (var hit = 0; hit < attackCount; hit++)
            {
                var hitDamage = (int)Math.Round(CalculateDamagePerHit(powerPerHit, user, target, ability.AttackType, ability.Attribute));
                totalDamage += hitDamage;
                damagePerHit[hit] += hitDamage;
            }
            target.ApplyDamage(totalDamage);

            foreach (var debuff in ability.TriggeredDebuffs ?? Array.Empty<DebuffDataAsset>())
            {
                statusEffectManager.TryApply(target.Id, debuff);
            }

            ability.ApplyAdditionalEffect(user.Id, target.Id, statusEffectManager, turnOrderCalculator, characters);
        }

        abilityMotionState.RequestMotion(new AbilityMotionRequest(ability.MotionStateName, damagePerHit));
    }

    // 1発あたりのダメージ = max(0, (Power + 使用者Attack - 対象Defense) × (1 - 属性耐性) × (1 - 攻撃属性耐性))
    static float CalculateDamagePerHit(float power, CharacterStatus user, CharacterStatus target, AttackType attackType, AttributeType attribute)
    {
        var rawDamage = power + (user.Attack - target.Defense);
        var attributeMultiplier = 1f - target.GetAttributeResistance(attribute);
        var attackTypeMultiplier = 1f - target.GetAttackTypeResistance(attackType);
        return Math.Max(0f, rawDamage * attributeMultiplier * attackTypeMultiplier);
    }

    static List<CharacterStatus> ResolveTargets(
        AbilityTarget target, CharacterStatus user, IReadOnlyList<CharacterStatus> characters, CharacterStatus selectedTarget)
    {
        switch (target)
        {
            case AbilityTarget.All:
                return characters.Where(c => c.Team != user.Team).ToList();
            case AbilityTarget.AllAlly:
                return characters.Where(c => c.Team == user.Team).ToList();
            case AbilityTarget.SingleAlly:
                return ToSingleList(selectedTarget ?? characters.FirstOrDefault(c => c.Team == user.Team));
            default:
                // Single: 選択結果が無ければ暫定的に敵側の先頭(0番目)を対象にする
                return ToSingleList(selectedTarget ?? characters.FirstOrDefault(c => c.Team != user.Team));
        }
    }

    static List<CharacterStatus> ToSingleList(CharacterStatus character) =>
        character == null ? new List<CharacterStatus>() : new List<CharacterStatus> { character };
}
