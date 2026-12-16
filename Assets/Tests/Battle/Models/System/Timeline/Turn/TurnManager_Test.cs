using System;
using System.Collections.Generic;
using NUnit.Framework;
using R3;
using UnityEngine;

public class TurnManager_Test
{
    [Test]
    // コンストラクタ呼び出し時点でUpcomingTurnsが初期状態(DefaultPreviewCount件)まで公開されていることを検証する
    public void Constructor_PublishesInitialUpcomingTurns()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());

            Assert.AreEqual(TurnManager.DefaultPreviewCount, turnManager.UpcomingTurns.CurrentValue.Count);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // AdvanceTurn()は最速のキャラクターを返すが、UpcomingTurnsの更新はEndTurnまで遅延されるため、
    // AdvanceTurn単体ではUpcomingTurns.Valueのインスタンスが差し替わらない(=リフレッシュされない)ことを検証する
    public void AdvanceTurn_ReturnsFastestCharacterButDoesNotRefreshPreview()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            var beforeAdvance = turnManager.UpcomingTurns.CurrentValue;

            var actor = turnManager.AdvanceTurn();

            Assert.AreEqual(CharacterTeam.Player, actor.Team);
            Assert.AreSame(beforeAdvance, turnManager.UpcomingTurns.CurrentValue);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // AdvanceTurnで遅延されたUpcomingTurnsの更新が、後続のEndTurn呼び出しで実際に行われる(Valueが新しいインスタンスに差し替わる)ことを検証する
    public void EndTurn_RefreshesUpcomingTurns()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            var actor = turnManager.AdvanceTurn();
            var beforeEndTurn = turnManager.UpcomingTurns.CurrentValue;

            turnManager.EndTurn(actor);

            Assert.AreNotSame(beforeEndTurn, turnManager.UpcomingTurns.CurrentValue);
            Assert.AreEqual(TurnManager.DefaultPreviewCount, turnManager.UpcomingTurns.CurrentValue.Count);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // EndTurnがTurnEndedを引数のactorで正しく発火することを検証する(UpcomingTurnsのリフレッシュ処理をEndTurnへ移設した後も、この通知自体は影響を受けないことの確認)
    public void EndTurn_RaisesTurnEndedWithGivenActor()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            CharacterStatus notified = null;
            turnManager.TurnEnded += actor => notified = actor;

            var actedCharacter = battleMemberManager.Characters[0];
            turnManager.EndTurn(actedCharacter);

            Assert.AreEqual(actedCharacter, notified);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // コンストラクタ直後はIsTurnDisplayReadyが初期値trueになっている(演出待ちの状態が無い前提)ことを検証する
    public void Constructor_IsTurnDisplayReadyDefaultsToTrue()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());

            Assert.IsTrue(turnManager.IsTurnDisplayReady.CurrentValue);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // NotifyTurnDisplayReady(false)を呼ぶとIsTurnDisplayReadyがfalseに変化することを検証する
    public void NotifyTurnDisplayReady_False_SetsIsTurnDisplayReadyToFalse()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());

            turnManager.NotifyTurnDisplayReady(false);

            Assert.IsFalse(turnManager.IsTurnDisplayReady.CurrentValue);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // false→trueの順で呼び出すと、IsTurnDisplayReadyが最終的にtrueへ戻ることを検証する
    public void NotifyTurnDisplayReady_True_AfterFalse_RestoresIsTurnDisplayReadyToTrue()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            turnManager.NotifyTurnDisplayReady(false);

            turnManager.NotifyTurnDisplayReady(true);

            Assert.IsTrue(turnManager.IsTurnDisplayReady.CurrentValue);
        }
        finally
        {
            cleanup();
        }
    }

    [Test]
    // NotifyTurnDisplayReadyの呼び出しが購読者に値の変化としてそのまま通知されることを検証する
    public void NotifyTurnDisplayReady_NotifiesSubscribers()
    {
        var (battleMemberManager, cleanup) = CreateBattleMemberManager();
        try
        {
            var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
            var received = new List<bool>();
            turnManager.IsTurnDisplayReady.Subscribe(v => received.Add(v));

            turnManager.NotifyTurnDisplayReady(false);
            turnManager.NotifyTurnDisplayReady(true);

            CollectionAssert.AreEqual(new[] { true, false, true }, received);
        }
        finally
        {
            cleanup();
        }
    }

    static (BattleMemberManager, Action cleanup) CreateBattleMemberManager()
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
