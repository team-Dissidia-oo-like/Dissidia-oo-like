using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

// BattleLoop が手番の終わりに、行動したキャラの加速で次の行動順を1つ上げることの検証。
// 根拠: チケット#364 実装方針「1. 加速 > 行動順」
// - 持ち主の行動が終わったとき(手番の終わり)、持ち主の次の行動順を1つ上げる
// - BattleLoop は手番の終わり、TurnManager.EndTurn(持続ターンの消化)より前に TurnEndHastenExecutor を呼ぶ(付いている最後の手番でも上げるため)
// フィクスチャは ExtraTurnBattle(実際のゲームと同じ前提)。行動する味方0の素早さだけ15に変え、敵0(10)・味方1(1)と組む。
//   初期ゲージ0で味方0が先に動き、行動後の予測は 敵0(あと3.33tick) → 味方0(あと6.67tick)。1つ上げると味方0が敵0より先になる
// EditModeでは UniTask.Yield(手番の終わりの次の周回)が進まないため、手番の終わり(Ended)の直後の状態だけを見る
public class BattleLoop_TurnEndHasten_Test
{
    ExtraTurnBattle _battle;
    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
    }

    [TearDown]
    public void TearDown()
    {
        _battle?.Dispose();
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    AccelerationBuffDataAsset GiveAcceleration(CharacterStatus owner, int duration)
    {
        var asset = ScriptableObject.CreateInstance<AccelerationBuffDataAsset>();
        asset.Name = "加速";
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        _created.Add(asset);
        Assert.IsTrue(_battle.Manager.TryApply(owner.Id, asset, owner), "前提: 加速が付かなかった");
        return asset;
    }

    void CreateBattle()
    {
        _battle = ExtraTurnBattle.Create();
        _battle.Actor.Speed = 15f;
        _battle.Enemies[0].Speed = 10f;
        _battle.Players[1].Speed = 1f;
        foreach (var character in _battle.Players.Concat(_battle.Enemies))
        {
            character.NextTurnCount = 0f;
        }
    }

    // 手番を1つ進める(味方0が敵0を攻撃し、モーションを終える)
    void PlayActorTurn()
    {
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended, "前提: 味方0の手番が終わっている");
    }

    CharacterStatus NextActor() =>
        new TurnOrderCalculator().Simulate(_battle.Players.Concat(_battle.Enemies).ToList(), 1)[0].Actor;

    // 加速が無ければ、手番の後の次の行動者は敵0のまま(基準)
    [Test]
    public async Task RunAsync_加速が無ければ次の行動者は敵0()
    {
        CreateBattle();

        PlayActorTurn();

        Assert.AreSame(_battle.Enemies[0], NextActor());

        await _battle.StopAsync();
    }

    // 加速が付いていれば、手番の終わりに行動順が1つ上がり、次の行動者は味方0になる
    [Test]
    public async Task RunAsync_加速が付いていれば手番の終わりに行動順が1つ上がる()
    {
        CreateBattle();
        GiveAcceleration(_battle.Actor, duration: 3);

        PlayActorTurn();

        Assert.AreSame(_battle.Actor, NextActor());

        await _battle.StopAsync();
    }

    // 加速が付いている最後の手番(残り1ターン)でも行動順が上がる。その手番の終わりで加速は切れる
    [Test]
    public async Task RunAsync_加速の最後の手番でも行動順が上がる()
    {
        CreateBattle();
        var acceleration = GiveAcceleration(_battle.Actor, duration: 1);

        PlayActorTurn();

        Assert.AreSame(_battle.Actor, NextActor());
        Assert.IsFalse(_battle.Manager.GetActiveEffects(_battle.Actor.Id).Any(e => e.Asset == acceleration), "前提: 最後の手番の終わりで加速は切れている");

        await _battle.StopAsync();
    }
}
