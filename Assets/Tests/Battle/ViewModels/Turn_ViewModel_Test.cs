using System.Collections.Generic;
using NUnit.Framework;
using R3;
using UnityEngine;

public class Turn_ViewModel_Test
{
    // TurnManager.UpcomingTurnsと同一のReadOnlyReactivePropertyインスタンスをそのまま公開しているか(薄いパススルーであること)を検証する
    [Test]
    public void Constructor_ExposesSameUpcomingTurnsInstanceAsTurnManager()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());

            var viewModel = new Turn_ViewModel(turnManager);

            Assert.AreSame(turnManager.UpcomingTurns, viewModel.UpcomingTurns);
        }
        finally
        {
            cleanup();
        }
    }

    // 構築直後のUpcomingTurns.CurrentValueがTurnManager側の初期値(8ターン先まで)とそのまま一致するかを検証する
    [Test]
    public void Constructor_InitialCurrentValueMatchesTurnManager()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());

            var viewModel = new Turn_ViewModel(turnManager);

            Assert.AreEqual(TurnManager.DefaultPreviewCount, viewModel.UpcomingTurns.CurrentValue.Count);
            CollectionAssert.AreEqual(turnManager.UpcomingTurns.CurrentValue, viewModel.UpcomingTurns.CurrentValue);
        }
        finally
        {
            cleanup();
        }
    }

    // TurnManager.AdvanceTurn()単体ではUpcomingTurnsの更新が遅延される(EndTurnまで発生しない)ため、
    // ViewModel経由の購読者にも初期値以外の通知が届かないことを検証する
    [Test]
    public void UpcomingTurns_Subscriber_ReceivesNoNotificationAfterAdvanceTurnAlone()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            var viewModel = new Turn_ViewModel(turnManager);

            var received = new List<IReadOnlyList<TurnNode>>();
            viewModel.UpcomingTurns.Subscribe(value => received.Add(value));

            turnManager.AdvanceTurn();

            Assert.AreEqual(1, received.Count);
        }
        finally
        {
            cleanup();
        }
    }

    // TurnManager.EndTurn()でUpcomingTurnsが更新された際、ViewModel経由の購読者にも同じ更新後の値がそのまま通知されるかを検証する
    [Test]
    public void UpcomingTurns_Subscriber_ReceivesUpdatedValueAfterEndTurn()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            var viewModel = new Turn_ViewModel(turnManager);

            var received = new List<IReadOnlyList<TurnNode>>();
            viewModel.UpcomingTurns.Subscribe(value => received.Add(value));

            var actor = turnManager.AdvanceTurn();
            turnManager.EndTurn(actor);

            Assert.AreEqual(2, received.Count);
            Assert.AreSame(turnManager.UpcomingTurns.CurrentValue, received[1]);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // NotifyTurnDisplayReady(false)を呼ぶとTurnManager.IsTurnDisplayReadyへそのまま中継されることを検証する
    public void NotifyTurnDisplayReady_False_RelaysToTurnManager()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            var viewModel = new Turn_ViewModel(turnManager);

            viewModel.NotifyTurnDisplayReady(false);

            Assert.IsFalse(turnManager.IsTurnDisplayReady.CurrentValue);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // false→trueの順でNotifyTurnDisplayReadyを呼ぶと、trueへの復帰もTurnManagerへそのまま中継されることを検証する
    public void NotifyTurnDisplayReady_True_AfterFalse_RelaysToTurnManager()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            var viewModel = new Turn_ViewModel(turnManager);
            viewModel.NotifyTurnDisplayReady(false);

            viewModel.NotifyTurnDisplayReady(true);

            Assert.IsTrue(turnManager.IsTurnDisplayReady.CurrentValue);
        }
        finally
        {
            cleanup();
        }
    }

    static (BattleMemberManager, System.Action cleanup) CreateBattleMemberManager()
    {
        var player = ScriptableObject.CreateInstance<PlayerDataAsset>();
        player.Name = "Player";
        player.Speed = 20f;
        player.HP = 100;

        var enemy = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemy.Name = "Enemy";
        enemy.Speed = 10f;
        enemy.HP = 100;

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(player, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemy, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);

        void Cleanup()
        {
            UnityEngine.Object.DestroyImmediate(player);
            UnityEngine.Object.DestroyImmediate(enemy);
        }

        return (battleMemberManager, Cleanup);
    }
}
