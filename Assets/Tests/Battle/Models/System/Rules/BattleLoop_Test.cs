using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public class BattleLoop_Test
{
    // 敵が全滅済みの状態でスタートすると、ターンを進めずに即座にプレイヤー勝利を返す
    [Test]
    public async Task RunAsync_ReturnsPlayerVictory_WhenAllEnemiesStartDead()
    {
        var (battleLoop, cleanup) = CreateBattleLoop(playerHp: 10, enemyHp: 0);
        try
        {
            var result = await battleLoop.RunAsync(CancellationToken.None);

            Assert.AreEqual(BattleResult.PlayerVictory, result);
        }
        finally
        {
            cleanup();
        }
    }

    // プレイヤーが全滅済みの状態でスタートすると、ターンを進めずに即座に敵勝利を返す
    [Test]
    public async Task RunAsync_ReturnsEnemyVictory_WhenAllPlayersStartDead()
    {
        var (battleLoop, cleanup) = CreateBattleLoop(playerHp: 0, enemyHp: 10);
        try
        {
            var result = await battleLoop.RunAsync(CancellationToken.None);

            Assert.AreEqual(BattleResult.EnemyVictory, result);
        }
        finally
        {
            cleanup();
        }
    }

    // どちらの陣営も生存していて勝敗が決まらない場合、キャンセルされるとそこで中断する
    [Test]
    public void RunAsync_StopsOnCancellation_WhenBattleNotYetResolved()
    {
        var (battleLoop, cleanup) = CreateBattleLoop(playerHp: 10, enemyHp: 10);
        try
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            // UniTask/Taskのキャンセル経路ではTaskCanceledException(OperationCanceledExceptionの派生)になるため、
            // 派生型も許容するCatchAsyncを使う
            Assert.CatchAsync<OperationCanceledException>(async () => await battleLoop.RunAsync(cts.Token));
        }
        finally
        {
            cleanup();
        }
    }

    static (BattleLoop, Action cleanup) CreateBattleLoop(int playerHp, int enemyHp)
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 20f;
        player.HP = playerHp;

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        enemy.HP = enemyHp;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, new BattleMenuManager(), statusEffectManager, specialParameterManager, new TurnOrderCalculator());

        void Cleanup()
        {
            UnityEngine.Object.DestroyImmediate(player);
            UnityEngine.Object.DestroyImmediate(enemy);
        }

        return (battleLoop, Cleanup);
    }
}
