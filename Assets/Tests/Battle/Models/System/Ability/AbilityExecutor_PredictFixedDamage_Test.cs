using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// 固定ダメージの技(AbilityDataAsset.IsFixedDamage = true)の、敵AIの予測(PredictDamagePerHit・PredictTotalDamage・「倒せる」判定)の検証。
// 根拠: Notionチケット#424「グラビティを固定ダメージにする 実装」の実装方針
//   「AbilityExecutor.PredictDamagePerHit / PredictTotalDamage と AbilityContext.PredictTarget(敵AIの『倒せる』判定):
//    上と同じルールで予測し、予測と実際のダメージを一致させる」
//   ルール: 対象の防御・属性耐性・攻撃タイプ耐性と、被ダメージが減る効果(気合を含む)は無視し、被ダメージが増える効果は掛ける
// 方針から決めきれず、こう仮定した点:
// - PredictDamagePerHit / PredictTotalDamage のシグネチャは従来のまま(ability, user, target, context)
// - IsFixedDamage は AbilityDataAsset の public bool フィールド(またはsetter付きプロパティ)で、テストから代入できる
// 共通の数値: 使用者(敵0)の素の攻撃力80・威力150・対象(味方0)は防御200・火耐性0.5・魔法耐性0.5 → 固定ダメージの1発は150
public class AbilityExecutor_PredictFixedDamage_Test
{
    const float Power = 150f;
    const int FixedDamage = 150;

    FormulaBattleFixture _f;
    HyoizanDebuffTestAssets _hyoizan;
    CharacterStatus _user;   // 予測する側(敵0)
    CharacterStatus _target; // 狙われる側(味方0)

    [SetUp]
    public void SetUp()
    {
        _f = FormulaBattleFixture.Create(new[] { 0f }, new[] { 80f });
        _hyoizan = new HyoizanDebuffTestAssets();
        _user = _f.Enemies[0];
        _target = _f.Players[0];
        _target.Defense = 200f;
        _target.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.5f },
        };
        _target.AttackTypeResistance = new List<AttackTypeResistanceEntry>
        {
            new AttackTypeResistanceEntry { Type = AttackType.Magic, Value = 0.5f },
        };
    }

    [TearDown]
    public void TearDown()
    {
        _hyoizan.Dispose();
        _f.Dispose();
    }

    // ---- PredictDamagePerHit ----

    // 1発の予測は、対象の防御・耐性を無視して150
    [Test]
    public void PredictDamagePerHit_防御と耐性を無視して150()
    {
        Assert.AreEqual(FixedDamage, PredictPerHit(CreateFixed()));
    }

    // 1発の予測は、実際にExecuteしたときの1発のダメージと一致する
    [Test]
    public void PredictDamagePerHit_実際のダメージと一致する()
    {
        var ability = CreateFixed();
        var predicted = PredictPerHit(ability);

        var actual = FormulaBattleFixture.AmountOf(_f.Execute(ability, _user, selectedTarget: _target), 0, _target);

        Assert.AreEqual(actual, predicted);
    }

    // 対象の被ダメージ×0.5の軽減(解除されないもの)は、予測にも掛けない
    [Test]
    public void PredictDamagePerHit_被ダメージが減る軽減は掛けない()
    {
        _f.Give(_target, _f.CreateReduction(0.5f, consumedByHit: false));

        Assert.AreEqual(FixedDamage, PredictPerHit(CreateFixed()));
    }

    // 対象の被ダメージ×1.5のデバフは、予測にも掛ける(225)
    [Test]
    public void PredictDamagePerHit_被ダメージが増えるデバフは掛ける()
    {
        _f.Give(_target, CreateDamageTakenUp(0.5f), _user);

        Assert.AreEqual(225, PredictPerHit(CreateFixed()));
    }

    // 被ダメージの増と減を両方持つ相手では、予測も実際のダメージと一致する
    [Test]
    public void PredictDamagePerHit_被ダメージの増と減を両方持つ相手でも実際と一致する()
    {
        _f.Give(_target, CreateDamageTakenUp(0.5f), _user);
        _f.Give(_target, _f.CreateReduction(0.5f, consumedByHit: false));
        var ability = CreateFixed();
        var predicted = PredictPerHit(ability);

        var actual = FormulaBattleFixture.AmountOf(_f.Execute(ability, _user, selectedTarget: _target), 0, _target);

        Assert.AreEqual(actual, predicted);
    }

    // ---- PredictTotalDamage ----

    // 気合を持つ相手への2回攻撃の合計予測は、気合を最初の1ヒットにも掛けず 150 × 2 = 300
    [Test]
    public void PredictTotalDamage_気合を最初のヒットにも掛けない()
    {
        _f.Give(_target, _f.CreateReduction(0.3f, consumedByHit: true));

        Assert.AreEqual(FixedDamage * 2, AbilityExecutor.PredictTotalDamage(CreateFixed(attackCount: 2), _user, _target, Context()));
    }

    // 被ダメージ×1.5のデバフを持つ相手への2回攻撃の合計予測は 225 × 2 = 450
    [Test]
    public void PredictTotalDamage_被ダメージが増えるデバフは全ヒットに掛ける()
    {
        _f.Give(_target, CreateDamageTakenUp(0.5f), _user);

        Assert.AreEqual(450, AbilityExecutor.PredictTotalDamage(CreateFixed(attackCount: 2), _user, _target, Context()));
    }

    // ---- 「倒せる」判定(CanDefeatConditionDataAsset) ----

    // 気合を持つ現在HP150の相手は、固定ダメージ150の1回攻撃で倒せると判定される(気合で減ると見込まない)
    [Test]
    public void CanDefeat_気合を持つ相手でも固定ダメージで倒せると判定される()
    {
        _f.Give(_target, _f.CreateReduction(0.3f, consumedByHit: true));
        _target.SetCurrentHp(FixedDamage);

        Assert.IsTrue(IsCanDefeatSatisfied(CreateFixed()));
    }

    // 防御・耐性の高い現在HP150の相手は、固定ダメージ150の1回攻撃で倒せると判定される(防御・耐性で減ると見込まない)
    [Test]
    public void CanDefeat_防御と耐性の高い相手でも固定ダメージで倒せると判定される()
    {
        _target.SetCurrentHp(FixedDamage);

        Assert.IsTrue(IsCanDefeatSatisfied(CreateFixed()));
    }

    // 現在HP151の相手は、固定ダメージ150の1回攻撃では倒せないと判定される(境界)
    [Test]
    public void CanDefeat_境界_現在HPが固定ダメージより1多い相手は倒せないと判定される()
    {
        _target.SetCurrentHp(FixedDamage + 1);

        Assert.IsFalse(IsCanDefeatSatisfied(CreateFixed()));
    }

    // ---- helpers ----

    // 対象の耐性が効く属性(火)・攻撃タイプ(魔法)の、威力150の固定ダメージの技
    AbilityDataAsset CreateFixed(int attackCount = 1)
    {
        var ability = _f.CreateAbility(Power, attackCount, AbilityTarget.Single, AttributeType.Fire, AttackType.Magic);
        ability.IsFixedDamage = true;
        return ability;
    }

    // 被ダメージを upRate だけ増やすデバフ(憑依斬のデバフと同じ型。与ダメージ・耐性は変えない)
    HyoizanDebuffDataAsset CreateDamageTakenUp(float upRate) =>
        _hyoizan.Create("被ダメアップ", 0f, upRate, AttributeType.Water, 0f);

    IAbilityContext Context() => _f.CreateContext(_user);

    int PredictPerHit(AbilityDataAsset ability) => AbilityExecutor.PredictDamagePerHit(ability, _user, _target, Context());

    bool IsCanDefeatSatisfied(AbilityDataAsset ability)
    {
        var condition = ScriptableObject.CreateInstance<CanDefeatConditionDataAsset>();
        try
        {
            var aliveOpponents = new List<CharacterStatus> { _target };
            return condition.IsSatisfied(new AbilityActivationContext(_user, ability, aliveOpponents, Context()));
        }
        finally
        {
            Object.DestroyImmediate(condition);
        }
    }
}
