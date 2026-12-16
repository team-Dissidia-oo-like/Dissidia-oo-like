using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

// 反撃の実行: AbilityExecutor.ExecuteCounter が、反撃のアビリティを通常の攻撃と同じ式で計算し、モーション要求にすることの検証。
// 根拠: Spec-Documents(ticket/333、PR #79) システム/アビリティ実行.md「反撃（カウンター）」の「反撃の中身」・全体の流れ・登場クラス AbilityExecutor、
//       設計判断/アビリティ実行.md D-230(通常のアビリティと同じ経路で、ダメージの式・軽減・HP反映・演出を共有。
//       すり替わり・かばう・予約・使用回数の消費・自身のバフ付与は通さない)、D-196(気合の解除はHP反映のとき)
// 仮定は CounterBattleFixture の冒頭コメントを参照。ExecuteCounter の戻り値は使わない(要求はAbilityMotionStateから受け取る)。
// 範囲外: クリティカル(ticket-314)・使用回数の非消費(ticket-334)は、ブランチを統合してから扱う
// 共通の数値: 反撃する側の攻撃力25・攻撃者の守備力5・威力0 → 軽減なしの1発は 0 + 25 - 5 = 20
public class AbilityExecutor_ExecuteCounter_Test
{
    const float CounterAttack = 25f;
    const float AttackerDefense = 5f;
    const int BaseDamage = 20;

    CounterBattleFixture _f;
    AbilityMotionState _state;
    AbilityDataAsset _counterAbility;
    CharacterStatus _counterer;  // 反撃する側(味方0)
    CharacterStatus _attacker;   // 攻撃者(敵0)
    CharacterStatus _enemy2;     // 攻撃者と同じチームの別の敵

    [SetUp]
    public void SetUp()
    {
        _f = CounterBattleFixture.Create(playerCount: 2, enemyCount: 2);
        _state = new AbilityMotionState();
        _counterAbility = _f.Assets.CreateCounterAbility();
        _counterer = _f.Players[0];
        _attacker = _f.Enemies[0];
        _enemy2 = _f.Enemies[1];
        _counterer.Attack = CounterAttack;
        _attacker.Defense = AttackerDefense;
        _f.Inner.AssertParticipants(_counterer, _attacker, _enemy2);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- モーション要求の中身 ----

    // 要求の行為者は反撃する側、名前は反撃、ステートは回転斬り(KaitenGiri)、狙う相手は攻撃者
    [Test]
    public void ExecuteCounter_要求は反撃する側の反撃で狙う相手は攻撃者()
    {
        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);

        Assert.AreEqual(_counterer.Id, request.ActorId);
        Assert.AreEqual("反撃", request.AbilityName);
        Assert.AreEqual("KaitenGiri", request.MotionStateName);
        Assert.AreSame(_attacker, request.FocusTarget);
    }

    // 1ヒットで、そのヒットの対象は攻撃者だけ
    [Test]
    public void ExecuteCounter_1ヒットで対象は攻撃者だけ()
    {
        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);

        Assert.AreEqual(1, request.Hits.Count);
        Assert.AreEqual(1, request.Hits[0].TargetDamages.Count);
        Assert.AreSame(_attacker, request.Hits[0].TargetDamages[0].Target);
    }

    // 近接物理・無属性(HPストッパーの解除条件の判定に使う属性・攻撃タイプ)
    [Test]
    public void ExecuteCounter_近接物理で無属性の要求になる()
    {
        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);

        Assert.AreEqual(AttackType.Melee, request.AttackType);
        Assert.AreEqual(AttributeType.None, request.Attribute);
    }

    // かばう組は付かない(反撃はかばわれない)
    [Test]
    public void ExecuteCounter_要求にかばう組は付かない()
    {
        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);

        Assert.IsNull(request.Cover);
    }

    // ---- ダメージの式 ----

    // 守備力が攻撃力を上回るときは0未満にならず、0ダメージ
    [Test]
    public void ExecuteCounter_守備力が攻撃力を上回るとダメージは0()
    {
        _attacker.Defense = 100f;

        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);

        Assert.AreEqual(0, ReductionBattleFixture.DamageOf(request, 0, _attacker));
    }

    // 気合はここで外れる: ヒット(NotifyHit)を反映すると、攻撃者の気合が解除される。要求を出した時点ではまだ外れない
    [Test]
    public void ExecuteCounter_気合はヒットの反映で外れる()
    {
        var focus = _f.Inner.CreateFocus();
        _f.Manager.TryApply(_attacker.Id, focus, _attacker);

        _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);
        Assert.IsTrue(_f.Inner.Has(_attacker, focus), "前提: 要求を出した時点ではまだ外れない");

        _state.NotifyHit();

        Assert.IsFalse(_f.Inner.Has(_attacker, focus));
    }

    // ---- HPへの反映 ----

    // ---- 通さないもの(D-230) ----

    // 攻撃者がかばわれる側(かばうが付いている)でも、反撃は攻撃者そのものに当たる(別の敵へすり替わらない)
    [Test]
    public void ExecuteCounter_攻撃者にかばうが付いていても攻撃者に当たる()
    {
        _f.GiveCover(covered: _attacker, coverer: _enemy2);

        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);

        Assert.AreSame(_attacker, request.FocusTarget);
        Assert.AreSame(_attacker, request.Hits[0].TargetDamages.Single().Target);
        Assert.IsNull(request.Cover);
    }

    // 反撃のアビリティが自身に付けるバフ(TriggeredBuffs)は付与しない
    [Test]
    public void ExecuteCounter_自身のバフは付与しない()
    {
        var buff = _f.Inner.CreateBuff("付いてはいけない");
        _counterAbility.TriggeredBuffs = new[] { buff };

        _f.ExecuteCounter(_counterAbility, _counterer, _attacker, _state);

        Assert.IsFalse(_f.Inner.Has(_counterer, buff));
    }

    // 反撃のモーション要求を出しても、反撃への反撃は起きない(反撃のダメージで新たなモーション要求が増えない)
    [Test]
    public void ExecuteCounter_要求は1件だけで反撃への反撃は出ない()
    {
        _f.GiveCounterStance(_attacker); // 攻撃者も構えを持つ
        var requests = new List<AbilityMotionRequest>();
        using var subscription = _state.OnMotionRequested.Subscribe(requests.Add);

        AbilityExecutor.ExecuteCounter(
            _counterAbility, _counterer, _attacker, _f.Inner.Characters, _f.Manager, _f.Inner.SpecialParameterManager,
            _f.Inner.TurnOrderCalculator, _state);
        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, requests.Count);
    }

    // すり替わり先を持つテスト用アビリティ
    class VariantAbilityDataAsset : AbilityDataAsset
    {
        public AbilityDataAsset Replacement;

        public override AbilityDataAsset ResolveVariant(IAbilityContext context) => Replacement;
    }
}
