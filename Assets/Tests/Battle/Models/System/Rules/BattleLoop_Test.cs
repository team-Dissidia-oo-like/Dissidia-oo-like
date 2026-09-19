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
        var (battleLoop, battleMenuManager, _, player, enemies, _, cleanup) =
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

    // TurnManager.IsTurnDisplayReadyがfalse(ターン順ストリップの演出中)の間は、
    // AdvanceTurn後の手番処理(プレイヤーならメニュー選択の開始)がまだ始まらないことを検証する
    [Test]
    public async Task RunAsync_DoesNotStartMenuSelection_WhileTurnDisplayNotReady()
    {
        var (battleLoop, battleMenuManager, turnManager, _, _, _, cleanup) =
            CreateBattleLoopForSingleActorTurn(AbilityTarget.Single, enemyCount: 1);
        try
        {
            turnManager.NotifyTurnDisplayReady(false);

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            Assert.AreEqual(0, battleMenuManager.AbilitySelectElements.CurrentValue.Count, "表示準備ができるまでメニュー選択は開始されないはず");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // IsTurnDisplayReadyがfalseの間は待機し、trueに変化した後に手番処理(メニュー選択の開始)が始まることを検証する
    [Test]
    public async Task RunAsync_StartsMenuSelection_AfterTurnDisplayReadyNotified()
    {
        var (battleLoop, battleMenuManager, turnManager, player, _, _, cleanup) =
            CreateBattleLoopForSingleActorTurn(AbilityTarget.Single, enemyCount: 1);
        try
        {
            turnManager.NotifyTurnDisplayReady(false);

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);
            Assert.AreEqual(0, battleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件として表示準備待機中はメニュー選択が開始されていないはず");

            turnManager.NotifyTurnDisplayReady(true);

            // IsTurnDisplayReady発火によるBattleLoop側の継続処理(StartSelectionの実行)は
            // NotifyTurnDisplayReadyの呼び出しと同期的には走らないため、CancelAndAwaitで実行を進めてから検証する
            await CancelAndAwait(runTask, cts);

            var abilityElements = battleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(1, abilityElements.Count, "表示準備完了後にメニュー選択が開始されるはず");
            Assert.AreSame(player.Abilities[0], abilityElements[0].Ability);
        }
        finally
        {
            cleanup();
        }
    }

    // 表示準備待機中にキャンセルされた場合、待機を抜けてOperationCanceledExceptionで中断し、
    // メニュー選択は開始されないまま終了することを検証する
    [Test]
    public async Task RunAsync_StopsOnCancellation_WhileWaitingForTurnDisplayReady()
    {
        var (battleLoop, battleMenuManager, turnManager, _, _, _, cleanup) =
            CreateBattleLoopForSingleActorTurn(AbilityTarget.Single, enemyCount: 1);
        try
        {
            turnManager.NotifyTurnDisplayReady(false);

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            await CancelAndAwait(runTask, cts);

            Assert.AreEqual(0, battleMenuManager.AbilitySelectElements.CurrentValue.Count, "待機中にキャンセルされた場合はメニュー選択が開始されないはず");
        }
        finally
        {
            cleanup();
        }
    }

    // プレイヤーの行動選択が確定するまで(AbilityExecutor実行前)はUpcomingTurnsがリフレッシュされず、
    // Confirm後にEndTurnが呼ばれて初めてリフレッシュされることを検証する(ターン順UIが行動完了前に消化演出を始めてしまう不具合の再発防止)
    [Test]
    public async Task RunAsync_DoesNotRefreshUpcomingTurns_UntilActorActionCompletes()
    {
        var (battleLoop, battleMenuManager, turnManager, _, _, abilityMotionState, cleanup) =
            CreateBattleLoopForSingleActorTurn(AbilityTarget.Single, enemyCount: 1);
        try
        {
            var beforeAdvance = turnManager.UpcomingTurns.CurrentValue;

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            // AdvanceTurn済み・選択待ちの状態だが、まだEndTurnは呼ばれていないためリフレッシュされていないはず
            Assert.AreSame(beforeAdvance, turnManager.UpcomingTurns.CurrentValue);

            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            // モーション再生Viewからの完了通知を模擬し、EndTurnまで進めるようにする(ダメージのHP反映はNotifyHit呼び出し時まで遅延されるため、先にNotifyHitを呼ぶ)
            abilityMotionState.NotifyHit();
            abilityMotionState.NotifyMotionFinished();

            // OnSelectionConfirmed発火によるBattleLoop側の継続処理(AbilityExecutor実行〜EndTurn)は
            // Confirmの呼び出しと同期的には走らないため、CancelAndAwaitで実行を進めてから検証する
            await CancelAndAwait(runTask, cts);

            Assert.AreNotSame(beforeAdvance, turnManager.UpcomingTurns.CurrentValue, "行動完了後のEndTurnでリフレッシュされているはず");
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
        var (battleLoop, battleMenuManager, _, _, enemies, abilityMotionState, cleanup) =
            CreateBattleLoopForSingleActorTurn(AbilityTarget.Single, enemyCount: 2);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            var targetIndex = battleMenuManager.EnemyTargetSelectElements.CurrentValue
                .First(e => e.Target == enemies[1]).Index;
            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: targetIndex);
            // ダメージのHP反映はNotifyHit呼び出し時まで遅延されるため、View完了通知を模擬する
            abilityMotionState.NotifyHit();

            // OnSelectionConfirmed発火によるBattleLoop側の継続処理(AbilityExecutor.Executeの実行)は
            // Confirmの呼び出しと同期的には走らないため、CancelAndAwaitで実行を進めてから結果を検証する
            await CancelAndAwait(runTask, cts);

            Assert.AreEqual(100, enemies[0].CurrentHp.CurrentValue, "選ばなかった敵にはダメージが入らないはず");
            Assert.AreEqual(90, enemies[1].CurrentHp.CurrentValue, "選んだ敵にダメージが入るはず");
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
        var (battleLoop, battleMenuManager, actor, ally, enemy, abilityMotionState, cleanup) = CreateBattleLoopForSingleAllyActorTurn();
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            Assert.IsTrue(battleMenuManager.IsSelectingAlly.CurrentValue, "SingleAllyはConfirmだけでは確定せず味方選択(State B)に遷移するはず");
            Assert.AreEqual(100, ally.CurrentHp.CurrentValue, "味方選択が完了するまではまだAbilityExecutorは実行されていないはず");

            var allyTargetIndex = battleMenuManager.AllyTargetSelectElements.CurrentValue
                .First(e => e.Target == ally).Index;
            battleMenuManager.ConfirmAlly(allyTargetIndex);
            // ダメージのHP反映はNotifyHit呼び出し時まで遅延されるため、View完了通知を模擬する
            abilityMotionState.NotifyHit();

            // OnSelectionConfirmed発火によるBattleLoop側の継続処理(AbilityExecutor.Executeの実行)は
            // ConfirmAllyの呼び出しと同期的には走らないため、CancelAndAwaitで実行を進めてから結果を検証する
            await CancelAndAwait(runTask, cts);

            Assert.AreEqual(90, ally.CurrentHp.CurrentValue, "選んだ味方にダメージが入るはず");
            Assert.AreEqual(100, actor.CurrentHp.CurrentValue, "行動者自身は対象にならないはず");
            Assert.AreEqual(100, enemy.CurrentHp.CurrentValue, "AllyTargetではなくEnemyTargetが使われた場合はここが減るはずなので、敵は対象にならないはず");
        }
        finally
        {
            cleanup();
        }
    }

    // 敵の手番になると、先頭のアビリティが対象未指定でAbilityExecutorに渡され、
    // AbilityExecutor側のフォールバックにより相手(プレイヤー)の先頭にダメージが入る
    [Test]
    public async Task RunAsync_ExecutesEnemyFirstAbilityAgainstFirstPlayer_WhenEnemyTurnBegins()
    {
        var (battleLoop, players, abilityMotionState, cleanup) = CreateBattleLoopForEnemyTurn(hasAbility: true);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);
            // ダメージのHP反映はNotifyHit呼び出し時まで遅延されるため、View完了通知を模擬する
            abilityMotionState.NotifyHit();

            Assert.AreEqual(90, players[0].CurrentHp.CurrentValue, "対象未指定時はAbilityExecutor側のフォールバックでプレイヤー0番目にダメージが入るはず");
            Assert.AreEqual(100, players[1].CurrentHp.CurrentValue, "フォールバック対象ではないプレイヤーにはダメージが入らないはず");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // アビリティを持たない敵の手番では、ExecuteEnemyTurn内のAbilities.Count == 0ガードにより何も実行されない
    [Test]
    public async Task RunAsync_DoesNothing_WhenEnemyHasNoAbilities()
    {
        var (battleLoop, players, _, cleanup) = CreateBattleLoopForEnemyTurn(hasAbility: false);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            Assert.AreEqual(100, players[0].CurrentHp.CurrentValue, "アビリティを持たない敵は何も実行しないはず");
            Assert.AreEqual(100, players[1].CurrentHp.CurrentValue, "アビリティを持たない敵は何も実行しないはず");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // HPストッパーが解除された場合、EndTurn(ターン順ストリップ更新につながる)は解除通知演出の完了
    // (HpStopperReleaseNoticeState.NotifyNoticeFinished)まで呼ばれない
    [Test]
    public async Task RunAsync_HpStopperが解除されると通知演出の完了までEndTurnが呼ばれない()
    {
        var (battleLoop, battleMenuManager, turnManager, hpStopperReleaseNoticeState, enemy, abilityMotionState, cleanup) =
            CreateBattleLoopForHpStopperTurn(stopHp: 30, enemyHp: 100);
        try
        {
            var beforeAdvance = turnManager.UpcomingTurns.CurrentValue;

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            abilityMotionState.NotifyHit();
            abilityMotionState.NotifyMotionFinished();

            Assert.IsTrue(enemy.HpStopper.IsReleased, "解除条件を満たしたヒットの時点で、確定自体は既に済んでいるはず");
            Assert.IsTrue(hpStopperReleaseNoticeState.IsPlaying.CurrentValue, "解除メッセージの通知が要求されているはず");
            Assert.AreSame(beforeAdvance, turnManager.UpcomingTurns.CurrentValue, "通知演出が終わるまではEndTurnが呼ばれず、ターン順は更新されないはず");

            hpStopperReleaseNoticeState.NotifyNoticeFinished(); // Viewからの表示完了通知を模擬する

            Assert.IsFalse(hpStopperReleaseNoticeState.IsPlaying.CurrentValue);
            Assert.AreNotSame(beforeAdvance, turnManager.UpcomingTurns.CurrentValue, "通知演出の完了後にEndTurnが呼ばれ、ターン順が更新されるはず");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // HPストッパーの解除条件を満たさない場合、確定(IsReleased)も通知要求も起きず、
    // 通常通りモーション終了後すぐにEndTurnが呼ばれる(0件のためHpStopperReleaseNoticeStateを待たない)
    [Test]
    public async Task RunAsync_HpStopperの解除条件を満たさない場合は通知待ちをせず即座にターンが進む()
    {
        var (battleLoop, battleMenuManager, turnManager, hpStopperReleaseNoticeState, enemy, abilityMotionState, cleanup) =
            CreateBattleLoopForHpStopperTurn(stopHp: 30, enemyHp: 100, releaseConditionResult: false);
        try
        {
            var beforeAdvance = turnManager.UpcomingTurns.CurrentValue;

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            abilityMotionState.NotifyHit();
            abilityMotionState.NotifyMotionFinished();

            Assert.IsFalse(enemy.HpStopper.IsReleased);
            Assert.IsFalse(hpStopperReleaseNoticeState.IsPlaying.CurrentValue, "解除が発生していないため通知は要求されないはず");
            Assert.AreNotSame(beforeAdvance, turnManager.UpcomingTurns.CurrentValue, "解除が無ければ通知待ちをせず即座にEndTurnが呼ばれるはず");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // HPストッパー発動中は、ダメージがStopHpを下回らずクランプされることをBattleLoop経由の一連の流れで確認する
    [Test]
    public async Task RunAsync_HpStopper発動中はダメージがStopHpで止まる()
    {
        var (battleLoop, battleMenuManager, _, _, enemy, abilityMotionState, cleanup) =
            CreateBattleLoopForHpStopperTurn(stopHp: 30, enemyHp: 100);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            battleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            abilityMotionState.NotifyHit(); // Power=1000相当の大ダメージだが、StopHpの30で止まるはず

            Assert.AreEqual(30, enemy.CurrentHp.CurrentValue);

            abilityMotionState.NotifyMotionFinished();
            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // HPストッパー検証用: 確実に先手を取る速いプレイヤー1人と、大ダメージの単発アビリティ・
    // HpStopper(StopHp指定・解除条件の結果を指定可能)を持つ敵1体を用意する
    static (BattleLoop battleLoop, BattleMenuManager battleMenuManager, TurnManager turnManager, HpStopperReleaseNoticeState hpStopperReleaseNoticeState, CharacterStatus enemy, AbilityMotionState abilityMotionState, Action cleanup)
        CreateBattleLoopForHpStopperTurn(int stopHp, int enemyHp, bool releaseConditionResult = true)
    {
        var created = new List<UnityEngine.Object>();

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 100f; // 敵より確実に速く、必ず先手になるようにする
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        created.Add(playerAsset);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Power = 1000f; // StopHpを大きく上回る大ダメージで、クランプの有無を明確に区別する
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        created.Add(ability);
        playerAsset.Abilities = new List<AbilityDataAsset> { ability };

        var releaseCondition = ScriptableObject.CreateInstance<StubHpStopperReleaseCondition>();
        releaseCondition.Result = releaseConditionResult;
        created.Add(releaseCondition);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = enemyHp;
        enemyAsset.HpStoppers = new List<HpStopperSetting> { new HpStopperSetting { StopHp = stopHp, ReleaseCondition = releaseCondition, ReleaseMessage = "HPストッパーが解除された！" } };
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
        var abilityMotionState = new AbilityMotionState();
        var hpStopperReleaseNoticeState = new HpStopperReleaseNoticeState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), hpStopperReleaseNoticeState, new TotalDamagePopupState());

        var enemy = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return (battleLoop, battleMenuManager, turnManager, hpStopperReleaseNoticeState, enemy, abilityMotionState, Cleanup);
    }

    // 戻り値を外部から制御できるテスト用の解除条件
    class StubHpStopperReleaseCondition : HpStopperReleaseCondition
    {
        public bool Result;

        public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) => Result;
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

    // BattleLoop.RunAsyncが戦闘開始演出の完了待ちで止まらないよう、完了済み状態のBattleIntroStateを用意する
    static BattleIntroState CreateFinishedIntroState()
    {
        var introState = new BattleIntroState();
        introState.NotifyFinished();
        return introState;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとStatusEffectManager内のDictionaryのキーに使えない(nullになる)ため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // Single/All/AllAlly検証用: 指定したTargetのアビリティを1つ持つ、確実に先手を取る速いプレイヤー1人とenemyCount体の遅い敵を用意する
    static (BattleLoop battleLoop, BattleMenuManager battleMenuManager, TurnManager turnManager, CharacterStatus player, List<CharacterStatus> enemies, AbilityMotionState abilityMotionState, Action cleanup)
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
        var abilityMotionState = new AbilityMotionState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

        var player = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return (battleLoop, battleMenuManager, turnManager, player, enemies, abilityMotionState, Cleanup);
    }

    // SingleAlly検証用: SingleAllyアビリティを持つ確実に先手を取る行動者、その行動者より遅い味方1人、敵1体を用意する
    static (BattleLoop battleLoop, BattleMenuManager battleMenuManager, CharacterStatus actor, CharacterStatus ally, CharacterStatus enemy, AbilityMotionState abilityMotionState, Action cleanup)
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
        var abilityMotionState = new AbilityMotionState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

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

        return (battleLoop, battleMenuManager, actor, ally, enemy, abilityMotionState, Cleanup);
    }

    // 敵ターン検証用: 確実に先手を取る速い敵1体(hasAbilityで先頭アビリティの有無を切り替える)と、
    // フォールバック対象(先頭)かどうかを見分けるための遅いプレイヤー2人を用意する
    static (BattleLoop battleLoop, List<CharacterStatus> players, AbilityMotionState abilityMotionState, Action cleanup)
        CreateBattleLoopForEnemyTurn(bool hasAbility)
    {
        var created = new List<UnityEngine.Object>();

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 100f; // プレイヤーより確実に速く、必ず先手になるようにする
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);

        if (hasAbility)
        {
            var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
            ability.Power = 10f;
            ability.AttackCount = 1;
            ability.Target = AbilityTarget.Single;
            created.Add(ability);
            enemyAsset.Abilities = new List<AbilityDataAsset> { ability };
        }

        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < 2; i++)
        {
            var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            playerAsset.Name = $"Player{i}";
            playerAsset.Speed = 10f;
            playerAsset.HP = 100;
            EnsureId(playerAsset);
            created.Add(playerAsset);
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            playerPairs,
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();
        var abilityMotionState = new AbilityMotionState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, new BattleMenuManager(), statusEffectManager, specialParameterManager, new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

        var players = new List<CharacterStatus>
        {
            battleMemberManager.Characters.First(c => c.Name == "Player0"),
            battleMemberManager.Characters.First(c => c.Name == "Player1"),
        };

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return (battleLoop, players, abilityMotionState, Cleanup);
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
        var abilityMotionState = new AbilityMotionState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, new BattleMenuManager(), statusEffectManager, specialParameterManager, new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

        void Cleanup()
        {
            UnityEngine.Object.DestroyImmediate(player);
            UnityEngine.Object.DestroyImmediate(enemy);
        }

        return (battleLoop, Cleanup);
    }
}
