using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// 技自身のデバフ(TriggeredDebuffs)が効く時点(ticket-395)のテストが共有する対戦フィクスチャ。
// 根拠: Spec-Documents システム/アビリティ実行.md「技自身のデバフが効く時点」、設計判断/アビリティ実行.md D-267・D-269
// キャラの用意は ReductionBattleFixture(本物の CharacterStatus・StatusEffectManager。HP1000・攻撃力0・守備力0・耐性なし)に任せ、
// 守備力ダウンの効き目が数値に出るよう、全員の守備力を BaseDefense にそろえる。
// ダメージ値はリテラルで比べず、「デバフを手で先に付けておいた相手に、デバフを持たない同じ技を撃ったときの値」と比べる。
// その比較相手を作るため、同じ前提の対戦をもう1つ(Twin)作れるようにしてある
public class TriggeredDebuffBattleFixture : IDisposable
{
    public const float BaseDefense = 100f;
    public const float Power = 100f;

    public ReductionBattleFixture Base { get; }
    public StatusEffectManager Manager => Base.Manager;
    public List<CharacterStatus> Players => Base.Players;
    public List<CharacterStatus> Enemies => Base.Enemies;
    public IReadOnlyList<CharacterStatus> Characters => Base.Characters;

    readonly List<Object> _created = new();

    TriggeredDebuffBattleFixture(ReductionBattleFixture baseFixture)
    {
        Base = baseFixture;
        foreach (var character in Characters)
        {
            character.Defense = BaseDefense;
        }
    }

    public static TriggeredDebuffBattleFixture Create(int playerCount, int enemyCount) =>
        new(ReductionBattleFixture.Create(playerCount, enemyCount));

    // ---- 効果・アビリティの作成 ----

    // 守備力ダウン(付与中、守備力を amount 下げる)
    public DefenseDownDebuffDataAsset CreateDefenseDown(string name = "守備力ダウン", float amount = 50f, EffectFrame frame = EffectFrame.None, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<DefenseDownDebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        asset.Amount = amount;
        _created.Add(asset);
        return asset;
    }

    // 属性耐性ダウン(付与中、attribute の耐性を amount 下げる)
    public AttributeResistanceDownDebuffDataAsset CreateResistanceDown(AttributeType attribute, string name = "耐性ダウン", float amount = 0.125f, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<AttributeResistanceDownDebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.None;
        asset.Attribute = attribute;
        asset.Amount = amount;
        _created.Add(asset);
        return asset;
    }

    // 威力 Power の攻撃。debuffs を TriggeredDebuffs に持たせる(空ならデバフを持たない同じ技)
    public AbilityDataAsset CreateAttack(
        AbilityTarget target = AbilityTarget.Single, int attackCount = 1, AttributeType attribute = AttributeType.None, params DebuffDataAsset[] debuffs)
    {
        var ability = Base.CreateAbility(target, Power, attackCount, attribute);
        ability.TriggeredDebuffs = debuffs;
        return ability;
    }

    // ---- 操作・確認 ----

    // holder に効果を手で付ける(付与者は source、省略すれば holder 自身)
    public void Give(CharacterStatus holder, StatusEffectDataAsset effect, CharacterStatus source = null)
    {
        Base.AssertParticipants(holder);
        Assert.IsTrue(Manager.TryApply(holder.Id, effect, source ?? holder), $"前提: {holder.Name} に {effect.Name} が付かなかった");
    }

    // アビリティを実行して、AbilityMotionStateに渡った要求を返す(乱数は渡さない=クリティカルの判定なし)
    public AbilityMotionRequest Execute(AbilityDataAsset ability, CharacterStatus user, CharacterStatus selectedTarget = null) =>
        Base.Execute(ability, user, new AbilityMotionState(), selectedTarget);

    // 全ヒットの、その対象ぶんのダメージを並べたもの
    public static int[] Damages(AbilityMotionRequest request, CharacterStatus target) =>
        request.Hits.Select(h => h.TargetDamages.Single(d => d.Target == target).Damage).ToArray();

    // 全ヒットの、その対象ぶんの弱点の印を並べたもの
    public static bool[] WeaknessFlags(AbilityMotionRequest request, CharacterStatus target) =>
        request.Hits.Select(h => h.TargetDamages.Single(d => d.Target == target).IsWeakness).ToArray();

    public bool Has(CharacterStatus character, StatusEffectDataAsset asset) => Base.Has(character, asset);

    public AbilityContext CreateContext(CharacterStatus user) =>
        new AbilityContext(user, Characters, Manager, Base.SpecialParameterManager);

    public void Dispose()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
        Base.Dispose();
    }
}
