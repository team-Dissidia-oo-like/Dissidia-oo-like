using NUnit.Framework;
using R3;
using UnityEngine;

// AbilityExecutor.Execute が、追撃するときの要求に「合計ダメージを持ち越す/持ち越した合計に足し続ける」印を付けることの検証(ticket-387)。
// 根拠: 2026-11-07 ユーザー判断(設計書には未反映。コーディネーター経由で受けた仕様)
//   - 追撃する1回目では合計ダメージを表示せず、2回目の終わりに両方を足した合計を表示する
//   - Execute は、追撃するとき(予約の HasFollowUp がtrue)に holdsTotalDamage: true、isFollowUp: true のときに continuesTotalDamage: true を付けて要求する
//   - 追撃しない技の合計の出方は変わらない(どちらの印も付かない)
// FollowUpAbilityDataAsset・isFollowUp の前提は AbilityExecutor_FollowUp_Test の冒頭コメントと同じ。
public class AbilityExecutor_FollowUpTotalDamage_Test
{
    CriticalBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _user;
    CharacterStatus _target;
    BuffDataAsset _gunner;

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _state = new AbilityMotionState();
        _user = _f.Players[0];
        _target = _f.Enemies[0];
        _user.Attack = CriticalBattleFixture.UserAttack;
        _gunner = _f.Track(ScriptableObject.CreateInstance<BuffDataAsset>());
        _gunner.Name = "天性の銃使い（テスト用）";
        _gunner.DurationTurns = 5;
        _gunner.Frame = EffectFrame.Silver;
        _gunner.Category = BuffCategory.Other;
        AbilityUseTestFixture.EnsureStatusEffectId(_gunner); // バフの判定はIdで行われるため採番する
        _f.Base.AssertParticipants(_user, _target);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 追撃する1回目(RequiredBuff をまとっている)の要求には、合計を持ち越す印(HoldsTotalDamage)が付く
    [Test]
    public void Execute_追撃する1回目の要求はHoldsTotalDamageがtrue()
    {
        _f.Give(_user, _gunner);

        var request = Run(CreateFollowUp(), isFollowUp: false);

        Assert.IsTrue(request.HoldsTotalDamage);
    }

    // 追撃する1回目の要求は、前の合計に足し続ける要求ではない(ContinuesTotalDamage はfalse)
    [Test]
    public void Execute_追撃する1回目の要求はContinuesTotalDamageがfalse()
    {
        _f.Give(_user, _gunner);

        var request = Run(CreateFollowUp(), isFollowUp: false);

        Assert.IsFalse(request.ContinuesTotalDamage);
    }

    // 追撃の2回目(isFollowUp)の要求には、持ち越した合計に足し続ける印(ContinuesTotalDamage)が付く
    [Test]
    public void Execute_isFollowUpの要求はContinuesTotalDamageがtrue()
    {
        _f.Give(_user, _gunner);

        var request = Run(CreateFollowUp(), isFollowUp: true);

        Assert.IsTrue(request.ContinuesTotalDamage);
    }

    // 追撃の2回目(isFollowUp)はさらに追撃しないので、合計を持ち越す印は付かない(HoldsTotalDamage はfalse)
    [Test]
    public void Execute_isFollowUpの要求はHoldsTotalDamageがfalse()
    {
        _f.Give(_user, _gunner);

        var request = Run(CreateFollowUp(), isFollowUp: true);

        Assert.IsFalse(request.HoldsTotalDamage);
    }

    // RequiredBuff が無くて追撃しないときは、どちらの印も付かない(合計の出方は今までどおり)
    [Test]
    public void Execute_追撃しないときはどちらの印も付かない()
    {
        var request = Run(CreateFollowUp(), isFollowUp: false);

        Assert.IsFalse(request.HoldsTotalDamage);
        Assert.IsFalse(request.ContinuesTotalDamage);
    }

    // 追撃を持たない土台の技は、使用者がバフをまとっていても、どちらの印も付かない
    [Test]
    public void Execute_土台の技にはどちらの印も付かない()
    {
        _f.Give(_user, _gunner);

        var request = Run(_f.CreateSingleAbility(attackCount: 3), isFollowUp: false);

        Assert.IsFalse(request.HoldsTotalDamage);
        Assert.IsFalse(request.ContinuesTotalDamage);
    }

    // ---- 部品 ----

    AbilityMotionRequest Run(AbilityDataAsset ability, bool isFollowUp)
    {
        AbilityMotionRequest? received = null;
        using var subscription = _state.OnMotionRequested.Subscribe(r => received = r);
        AbilityExecutor.Execute(
            ability, _user, _f.Characters, _f.Manager, _f.Base.SpecialParameterManager, _f.Base.TurnOrderCalculator, _state,
            selectedTarget: _target, random: _f.Random, isFollowUp: isFollowUp);
        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    // アクアバレット相当: 単体・3ヒット・RequiredBuff は _gunner
    FollowUpAbilityDataAsset CreateFollowUp()
    {
        var ability = _f.Track(ScriptableObject.CreateInstance<FollowUpAbilityDataAsset>());
        ability.Name = "2-アクアバレット";
        ability.Power = CriticalBattleFixture.Power;
        ability.AttackCount = 3;
        ability.MotionStateName = "AquaBullet";
        ability.Target = AbilityTarget.Single;
        ability.AttackType = AttackType.Ranged;
        ability.Attribute = AttributeType.Water;
        ability.RequiredBuff = _gunner;
        return ability;
    }
}
