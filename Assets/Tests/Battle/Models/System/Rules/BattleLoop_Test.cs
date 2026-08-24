using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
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

    // プレイヤーの手番になると、BattleMenuManagerにアビリティ選択が開始され選択候補(アビリティ・敵ターゲット)が構築される
    [Test]
    public async Task RunAsync_StartsMenuSelection_WhenPlayerTurnBegins()
    {
        var (battleLoop, battleMenuManager, player, enemies, cleanup) =
            CreateBattleLoopForSingleActorTurn(AbilityTarget.Single, enemyCount: 1);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            var abilityElements = battleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(1, abilityElements.Count);
            Assert.AreSame(player.Abilities[0], abilityElements[0].Ability);

            var enemyTargetElements = battleMenuManager.EnemyTargetSelectElements.CurrentValue;
            Assert.AreEqual(1, enemyTargetElements.Count);
            Assert.AreSame(enemies[0], enemyTargetElements[0].Target);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // SingleAlly以外(Single/All/AllAlly)のアビリティでは、確定した敵ターゲットの候補indexに対応するキャラだけがAbilityExecutorの対象になる
    [Test]
    public async Task RunAsync_ExecutesAbilityOnConfirmedEnemyTarget_ForSingleTargetAbility()
    {
        var (battleLoop, battleMenuManager, _, enemies, cleanup) =
            CreateBattleLoopForSingleActorTurn(AbilityTarget.Single, enemyCount: 2);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            var targetIndex = battleMenuManager.EnemyTargetSelectElements.CurrentValue
                .First(e => e.Target == enemies[1]).Index;
            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: targetIndex);

            // OnSelectionConfirmed発火によるBattleLoop側の継続処理(AbilityExecutor.Executeの実行)は
            // Confirmの呼び出しと同期的には走らないため、CancelAndAwaitで実行を進めてから結果を検証する
            await CancelAndAwait(runTask, cts);

            Assert.AreEqual(100, enemies[0].CurrentHp, "選ばなかった敵にはダメージが入らないはず");
            Assert.AreEqual(90, enemies[1].CurrentHp, "選んだ敵にダメージが入るはず");
        }
        finally
        {
            cleanup();
        }
    }

    // SingleAllyの場合、確定したAllyTargetが実際のAbilityExecutorの対象になる(EnemyTargetや行動者自身は対象にならない)
    [Test]
    public async Task RunAsync_UsesAllyTarget_NotEnemyTargetOrActor_ForSingleAllyAbility()
    {
        var (battleLoop, battleMenuManager, actor, ally, enemy, cleanup) = CreateBattleLoopForSingleAllyActorTurn();
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            Assert.IsTrue(battleMenuManager.IsSelectingAlly.CurrentValue, "SingleAllyはConfirmだけでは確定せず味方選択(State B)に遷移するはず");
            Assert.AreEqual(100, ally.CurrentHp, "味方選択が完了するまではまだAbilityExecutorは実行されていないはず");

            var allyTargetIndex = battleMenuManager.AllyTargetSelectElements.CurrentValue
                .First(e => e.Target == ally).Index;
            battleMenuManager.ConfirmAlly(allyTargetIndex);

            // OnSelectionConfirmed発火によるBattleLoop側の継続処理(AbilityExecutor.Executeの実行)は
            // ConfirmAllyの呼び出しと同期的には走らないため、CancelAndAwaitで実行を進めてから結果を検証する
            await CancelAndAwait(runTask, cts);

            Assert.AreEqual(90, ally.CurrentHp, "選んだ味方にダメージが入るはず");
            Assert.AreEqual(100, actor.CurrentHp, "行動者自身は対象にならないはず");
            Assert.AreEqual(100, enemy.CurrentHp, "AllyTargetではなくEnemyTargetが使われた場合はここが減るはずなので、敵は対象にならないはず");
        }
        finally
        {
            cleanup();
        }
    }

    // 敵の手番ではメニュー選択もアビリティ実行も一切発生しない(#99以前の挙動を維持)
    [Test]
    public async Task RunAsync_DoesNotStartMenuSelectionOrExecuteAbility_OnEnemyTurn()
    {
        var (battleLoop, battleMenuManager, player, enemy, cleanup) = CreateBattleLoopForEnemyFirstTurn();
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            Assert.AreEqual(0, battleMenuManager.AbilitySelectElements.CurrentValue.Count);
            Assert.AreEqual(0, battleMenuManager.EnemyTargetSelectElements.CurrentValue.Count);
            Assert.AreEqual(100, player.CurrentHp);
            Assert.AreEqual(100, enemy.CurrentHp);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // キャンセルトークンを発火させ、RunAsyncがOperationCanceledException(の派生)で中断することを確認してから返す
    static async Task CancelAndAwait(UniTask<BattleResult> runTask, CancellationTokenSource cts)
    {
        cts.Cancel();
        try
        {
            await runTask;
            Assert.Fail("キャンセル後はOperationCanceledExceptionが送出されるはず");
        }
        catch (OperationCanceledException)
        {
        }
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとStatusEffectManager内のDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // Single/All/AllAlly検証用: 指定したTargetのアビリティを1つ持つ、確実に先手を取る速いプレイヤー1人とenemyCount体の遅い敵を用意する
    static (BattleLoop battleLoop, BattleMenuManager battleMenuManager, CharacterStatus player, List<CharacterStatus> enemies, Action cleanup)
        CreateBattleLoopForSingleActorTurn(AbilityTarget abilityTarget, int enemyCount)
    {
        var created = new List<UnityEngine.Object>();

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 100f; // 敵より確実に速く、必ず先手になるようにする
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        created.Add(playerAsset);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = abilityTarget;
        created.Add(ability);
        playerAsset.Abilities = new List<AbilityDataAsset> { ability };

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            EnsureId(enemyAsset);
            created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            enemyPairs);

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();
        var battleMenuManager = new BattleMenuManager();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, new TurnOrderCalculator());

        var player = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return (battleLoop, battleMenuManager, player, enemies, Cleanup);
    }

    // SingleAlly検証用: SingleAllyアビリティを持つ確実に先手を取る行動者、その行動者より遅い味方1人、敵1体を用意する
    static (BattleLoop battleLoop, BattleMenuManager battleMenuManager, CharacterStatus actor, CharacterStatus ally, CharacterStatus enemy, Action cleanup)
        CreateBattleLoopForSingleAllyActorTurn()
    {
        var created = new List<UnityEngine.Object>();

        var actorAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        actorAsset.Name = "Actor";
        actorAsset.Speed = 100f; // allyより確実に速く、必ず先手になるようにする
        actorAsset.HP = 100;
        EnsureId(actorAsset);
        created.Add(actorAsset);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.SingleAlly;
        created.Add(ability);
        actorAsset.Abilities = new List<AbilityDataAsset> { ability };

        var allyAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        allyAsset.Name = "Ally";
        allyAsset.Speed = 5f;
        allyAsset.HP = 100;
        EnsureId(allyAsset);
        created.Add(allyAsset);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(actorAsset, 0), new PlayerDataPositionPair(allyAsset, 1) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();
        var battleMenuManager = new BattleMenuManager();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, new TurnOrderCalculator());

        var actor = battleMemberManager.Characters.First(c => c.Name == "Actor");
        var ally = battleMemberManager.Characters.First(c => c.Name == "Ally");
        var enemy = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return (battleLoop, battleMenuManager, actor, ally, enemy, Cleanup);
    }

    // 敵ターン検証用: 敵がプレイヤーより確実に速く、必ず敵が先手になる1vs1構成を用意する(アビリティは不要)
    static (BattleLoop battleLoop, BattleMenuManager battleMenuManager, CharacterStatus player, CharacterStatus enemy, Action cleanup)
        CreateBattleLoopForEnemyFirstTurn()
    {
        var created = new List<UnityEngine.Object>();

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 5f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        created.Add(playerAsset);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 100f; // playerより確実に速く、必ず先手になるようにする
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();
        var battleMenuManager = new BattleMenuManager();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, new TurnOrderCalculator());

        var player = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemy = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return (battleLoop, battleMenuManager, player, enemy, Cleanup);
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
