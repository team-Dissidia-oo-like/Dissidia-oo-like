using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// 手番の終わりに、行動したキャラの加速(HastensOnOwnTurnEnd)で次の行動順を1つ上げる TurnEndHastenExecutor の検証。
// 根拠: チケット#364 実装方針「1. 加速 > 行動順」
// - TurnEndHastenExecutor.Apply(CharacterStatus actor, StatusEffectManager, TurnOrderCalculator, IReadOnlyList<CharacterStatus> characters)(static。戻り値bool=上げたか)
// - actorが生きていて HastensOnOwnTurnEnd の効果を持っていれば Hasten を1回だけ呼ぶ(複数付いていても1つだけ上げる)
// - 持っていない・倒れているなら何もしない
// フィクスチャ: 行動したキャラ(味方0。速度15・ゲージ0 → 6.67tick)、敵0(速度10・ゲージ50 → 5tick)、敵1(速度10・ゲージ40 → 6tick)。
//   予測は 敵0 → 敵1 → 味方0。1つ上げると 敵0 → 味方0 → 敵1、2つ上げてしまうと 味方0 → 敵0 → 敵1 になる
public class TurnEndHastenExecutor_Test
{
    ReductionBattleFixture _f;
    List<Object> _created;
    CharacterStatus _actor;
    CharacterStatus _enemy0;
    CharacterStatus _enemy1;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 2);
        _created = new List<Object>();
        _actor = _f.Players[0];
        _enemy0 = _f.Enemies[0];
        _enemy1 = _f.Enemies[1];
        _actor.Speed = 15f;
        _actor.NextTurnCount = 0f;
        _enemy0.Speed = 10f;
        _enemy0.NextTurnCount = 50f;
        _enemy1.Speed = 10f;
        _enemy1.NextTurnCount = 40f;
        _f.AssertParticipants(_actor, _enemy0, _enemy1);
        Assert.AreEqual(new[] { _enemy0, _enemy1, _actor }, Order(3), "前提: 予測は 敵0 → 敵1 → 味方0");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _f.Dispose();
    }

    AccelerationBuffDataAsset CreateAcceleration(string name = "加速")
    {
        var asset = ScriptableObject.CreateInstance<AccelerationBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        _created.Add(asset);
        return asset;
    }

    CharacterStatus[] Order(int count) =>
        _f.TurnOrderCalculator.Simulate(_f.Characters, count).Select(n => n.Actor).ToArray();

    bool Apply() => TurnEndHastenExecutor.Apply(_actor, _f.Manager, _f.TurnOrderCalculator, _f.Characters);

    // 加速が付いていれば、行動順を1つ上げる(敵0 → 敵1 → 味方0 が 敵0 → 味方0 → 敵1 になる)
    [Test]
    public void Apply_加速が付いていれば行動順を1つ上げる()
    {
        _f.Manager.TryApply(_actor.Id, CreateAcceleration(), _actor);

        Apply();

        Assert.AreEqual(new[] { _enemy0, _actor, _enemy1 }, Order(3));
    }

    // 加速が付いていて上げたときはtrueを返す
    [Test]
    public void Apply_上げたときはtrueを返す()
    {
        _f.Manager.TryApply(_actor.Id, CreateAcceleration(), _actor);

        Assert.IsTrue(Apply());
    }

    // 加速が付いていて上げたときは、Hastenedが1回発火する
    [Test]
    public void Apply_上げたときはHastenedが1回発火する()
    {
        _f.Manager.TryApply(_actor.Id, CreateAcceleration(), _actor);
        var count = 0;
        _f.TurnOrderCalculator.Hastened += () => count++;

        Apply();

        Assert.AreEqual(1, count);
    }

    // 加速が2つ付いていても、上げるのは1つだけ(先頭までは上がらない)
    [Test]
    public void Apply_加速が2つ付いていても1つだけ上げる()
    {
        _f.Manager.TryApply(_actor.Id, CreateAcceleration("加速A"), _actor);
        _f.Manager.TryApply(_actor.Id, CreateAcceleration("加速B"), _actor);

        Apply();

        Assert.AreEqual(new[] { _enemy0, _actor, _enemy1 }, Order(3));
    }

    // 加速が2つ付いていても、Hastenは1回だけ(Hastenedの発火も1回)
    [Test]
    public void Apply_加速が2つ付いていてもHastenedは1回()
    {
        _f.Manager.TryApply(_actor.Id, CreateAcceleration("加速A"), _actor);
        _f.Manager.TryApply(_actor.Id, CreateAcceleration("加速B"), _actor);
        var count = 0;
        _f.TurnOrderCalculator.Hastened += () => count++;

        Apply();

        Assert.AreEqual(1, count);
    }

    // 効果が何も付いていなければ、何もせずfalseを返す(ゲージも変わらない)
    [Test]
    public void Apply_効果が無ければ何もせずfalse()
    {
        var result = Apply();

        Assert.IsFalse(result);
        Assert.AreEqual(0f, _actor.NextTurnCount);
    }

    // 行動順を上げない効果(素のバフ)だけなら、何もせずfalseを返す
    [Test]
    public void Apply_行動順を上げない効果だけなら何もせずfalse()
    {
        _f.Manager.TryApply(_actor.Id, _f.CreateBuff("素のバフ"), _actor);

        var result = Apply();

        Assert.IsFalse(result);
        Assert.AreEqual(0f, _actor.NextTurnCount);
    }

    // 別のキャラに付いた加速では、行動したキャラの行動順は上がらない
    [Test]
    public void Apply_別のキャラの加速では上げない()
    {
        _f.Manager.TryApply(_enemy1.Id, CreateAcceleration(), _enemy1);

        var result = Apply();

        Assert.IsFalse(result);
        Assert.AreEqual(0f, _actor.NextTurnCount);
        Assert.AreEqual(40f, _enemy1.NextTurnCount);
    }

    // 行動したキャラが倒れていれば、加速が付いていても何もせずfalseを返す(Hastenedも発火しない)
    [Test]
    public void Apply_倒れていれば加速があっても何もせずfalse()
    {
        _f.Manager.TryApply(_actor.Id, CreateAcceleration(), _actor);
        _actor.SetCurrentHp(0);
        var count = 0;
        _f.TurnOrderCalculator.Hastened += () => count++;

        var result = Apply();

        Assert.IsFalse(_actor.IsAlive, "前提: 行動したキャラは倒れている");
        Assert.IsFalse(result);
        Assert.AreEqual(0f, _actor.NextTurnCount);
        Assert.AreEqual(0, count);
    }
}
