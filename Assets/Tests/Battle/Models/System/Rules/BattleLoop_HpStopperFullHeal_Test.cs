using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using R3;
using UnityEngine;

// HPストッパーの解除が確定したときに、BattleLoopが味方全員の全回復を再生し、解除通知と全回復の両方の演出が終わってから
// ターンを進めることを検証する。
// 根拠: チケット#400 実装方針「仕様」「変更・追加するクラスとメソッド > BattleLoop.ConfirmHpStopperMessagesAsync」
// - 契機は CommitPendingReleases が1件以上の解除を確定させたとき。発動(初めてStopHpに達した)だけでは全回復しない
// - 同じ CommitPendingReleases で複数体が解除されても全回復は1回だけ。段階式ストッパーはどの段の解除でも全回復する
// - 通知メッセージの RequestNotice と同時に CreateFullHealRequest() の要求を再生し、通知の終了と全回復演出の終了の両方を待つ
// フィクスチャ: 確実に先手を取るプレイヤー(Attacker)と遅い味方(Ally)、HPストッパーを持つ遅い敵。
// 解除のシナリオでは、敵はストッパーが発動済み(発動通知も消化済み)でHPがStopHpちょうどの状態から始め、
// Attackerの攻撃1回で解除が予約・確定する(発動通知は出ず、解除通知だけが出る)。
// EditModeではUniTask.Yield(手番の終わりの次の周回)が進まないため、最初の手番だけを検証する(BattleLoop_Test等と同じ作法)
public class BattleLoop_HpStopperFullHeal_Test
{
    const int StopHp = 30;

    List<UnityEngine.Object> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<UnityEngine.Object>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
        }
    }

    // 解除が確定すると、攻撃のモーションの後に全回復の要求(生存している味方全員への回復)がAbilityMotionStateへ出される
    [Test]
    public async Task RunAsync_解除確定で全回復の要求が出る()
    {
        var battle = CreateBattle(Scenario.Release);
        var requests = SubscribeRequests(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);

        var fullHeals = requests.Where(IsFullHealRequest).ToList();
        Assert.AreEqual(1, fullHeals.Count);
        CollectionAssert.AreEquivalent(new[] { battle.Attacker, battle.Ally }, fullHeals[0].Hits.SelectMany(h => h.TargetDamages).Select(td => td.Target).ToList());

        await CancelAndAwait(runTask, cts);
    }

    // 全回復の要求が出た時点で、解除通知も表示中になっている(通知と全回復の演出を同時に始める)
    [Test]
    public async Task RunAsync_解除確定時は解除通知と全回復が同時に始まる()
    {
        var battle = CreateBattle(Scenario.Release);
        var requests = SubscribeRequests(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);

        Assert.AreEqual(1, requests.Count(IsFullHealRequest), "全回復の要求が出ているはず");
        Assert.IsTrue(battle.NoticeState.IsPlaying.CurrentValue, "解除通知も同時に表示中のはず");

        await CancelAndAwait(runTask, cts);
    }

    // 全回復のヒットの時点で、HPが減っていた味方は最大HPまで回復する
    [Test]
    public async Task RunAsync_全回復のヒットで味方が最大HPになる()
    {
        var battle = CreateBattle(Scenario.Release);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);
        Assert.Less(battle.Ally.CurrentHp.CurrentValue, battle.Ally.MaxHp, "事前条件: 全回復のヒット前は味方のHPが減っているはず");

        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(battle.Attacker.MaxHp, battle.Attacker.CurrentHp.CurrentValue);
        Assert.AreEqual(battle.Ally.MaxHp, battle.Ally.CurrentHp.CurrentValue);

        battle.AbilityMotionState.NotifyMotionFinished();
        await CancelAndAwait(runTask, cts);
    }

    // 解除通知の表示が終わっても、全回復の演出が終わるまではターンが進まない
    [Test]
    public async Task RunAsync_通知が終わっても全回復の演出が終わるまでターンが進まない()
    {
        var battle = CreateBattle(Scenario.Release);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);
        battle.NoticeState.NotifyNoticeFinished();

        Assert.IsFalse(battle.NoticeState.IsPlaying.CurrentValue, "事前条件: 通知の表示は終わっているはず");
        Assert.AreSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "全回復の演出が終わるまではEndTurnが呼ばれないはず");

        await CancelAndAwait(runTask, cts);
    }

    // 全回復の演出が終わっても、解除通知の表示が終わるまではターンが進まない
    [Test]
    public async Task RunAsync_全回復の演出が終わっても通知が終わるまでターンが進まない()
    {
        var battle = CreateBattle(Scenario.Release);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        Assert.IsTrue(battle.NoticeState.IsPlaying.CurrentValue, "事前条件: 通知はまだ表示中のはず");
        Assert.AreSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "通知の表示が終わるまではEndTurnが呼ばれないはず");

        await CancelAndAwait(runTask, cts);
    }

    // 解除通知と全回復の両方の演出が終わったら、ターンが進む
    [Test]
    public async Task RunAsync_通知と全回復の両方が終わったらターンが進む()
    {
        var battle = CreateBattle(Scenario.Release);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
        battle.NoticeState.NotifyNoticeFinished();

        Assert.AreNotSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "両方の演出が終わったらEndTurnが呼ばれるはず");

        await CancelAndAwait(runTask, cts);
    }

    // 発動(HPが初めてStopHpに達した)だけでは、通知は出ても全回復の要求は出ない
    [Test]
    public async Task RunAsync_発動だけでは全回復しない()
    {
        var battle = CreateBattle(Scenario.ActivationOnly);
        var requests = SubscribeRequests(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);

        Assert.IsTrue(battle.Enemies[0].HpStopper.HasActivated, "事前条件: ストッパーが発動しているはず");
        Assert.IsTrue(battle.NoticeState.IsPlaying.CurrentValue, "事前条件: 発動通知が表示中のはず");
        Assert.AreEqual(0, requests.Count(IsFullHealRequest));

        await CancelAndAwait(runTask, cts);
    }

    // 発動だけのときは、発動通知が終われば(全回復を待たずに)ターンが進む
    [Test]
    public async Task RunAsync_発動だけのときは通知が終わればターンが進む()
    {
        var battle = CreateBattle(Scenario.ActivationOnly);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);
        battle.NoticeState.NotifyNoticeFinished();

        Assert.AreNotSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue);

        await CancelAndAwait(runTask, cts);
    }

    // 発動だけのときは、味方のHPは変わらない
    [Test]
    public async Task RunAsync_発動だけでは味方のHPは変わらない()
    {
        var battle = CreateBattle(Scenario.ActivationOnly);
        var allyHpBefore = battle.Ally.CurrentHp.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);
        battle.NoticeState.NotifyNoticeFinished();

        Assert.AreEqual(allyHpBefore, battle.Ally.CurrentHp.CurrentValue);

        await CancelAndAwait(runTask, cts);
    }

    // 解除条件を満たさない(発動も解除も無い)ときは、全回復の要求は出ない
    [Test]
    public async Task RunAsync_解除が無ければ全回復しない()
    {
        var battle = CreateBattle(Scenario.NoRelease);
        var requests = SubscribeRequests(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);

        Assert.IsFalse(battle.Enemies[0].HpStopper.HasPendingRelease || battle.Enemies[0].HpStopper.IsReleased, "事前条件: 解除は起きていないはず");
        Assert.AreEqual(0, requests.Count(IsFullHealRequest));

        await CancelAndAwait(runTask, cts);
    }

    // 同じ攻撃(同じCommitPendingReleases)で2体のストッパーが解除されても、全回復の要求は1回だけ
    [Test]
    public async Task RunAsync_複数体が同時に解除されても全回復は1回だけ()
    {
        var battle = CreateBattle(Scenario.Release, enemyCount: 2);
        var requests = SubscribeRequests(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);
        Assert.IsTrue(battle.Enemies.All(e => e.HpStopper == null || e.HpStopper.IsReleased), "事前条件: 2体とも解除が確定しているはず");
        // 全回復の演出と、2件の解除通知を最後まで流す
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
        battle.NoticeState.NotifyNoticeFinished();
        battle.NoticeState.NotifyNoticeFinished();

        Assert.AreEqual(1, requests.Count(IsFullHealRequest));

        await CancelAndAwait(runTask, cts);
    }

    // 段階式ストッパーの2段目の解除でも、全回復の要求が出る
    [Test]
    public async Task RunAsync_段階式ストッパーの2段目の解除でも全回復する()
    {
        var battle = CreateBattle(Scenario.Release, secondStage: true);
        var requests = SubscribeRequests(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        PlayAttack(battle);

        Assert.AreEqual(1, requests.Count(IsFullHealRequest));

        await CancelAndAwait(runTask, cts);
    }

    enum Scenario
    {
        Release,        // 発動済み・HPがStopHpちょうど・解除条件を満たす → 攻撃で解除が確定する
        ActivationOnly, // 未発動・HPは最大・解除条件を満たす → 攻撃でHPがStopHpに達して発動するだけ(未発動の間は解除条件を評価しない)
        NoRelease,      // 発動済み・HPがStopHpちょうど・解除条件を満たさない → 何も起きない
    }

    class FullHealBattle
    {
        public BattleLoop BattleLoop;
        public BattleMenuManager BattleMenuManager;
        public TurnManager TurnManager;
        public AbilityMotionState AbilityMotionState;
        public HpStopperReleaseNoticeState NoticeState;
        public CharacterStatus Attacker; // 先手を取るプレイヤー(HP200のうち50)
        public CharacterStatus Ally;     // 遅い味方(HP300のうち10)
        public List<CharacterStatus> Enemies;
    }

    // 確実に先手を取るプレイヤー(Attacker・大ダメージのアビリティ1つ。enemyCountが2以上なら全体攻撃)と遅い味方(Ally)、
    // HPストッパー(StopHp=30)を持つ遅い敵をenemyCount体用意する。敵の状態はscenarioのとおりにしておく。
    // secondStageなら段階式ストッパー(1段目StopHp=60・2段目StopHp=30)にし、1段目は解除済みとして2段目をアクティブにしておく
    FullHealBattle CreateBattle(Scenario scenario, int enemyCount = 1, bool secondStage = false)
    {
        var attackerAsset = CreatePlayerAsset("Attacker", speed: 100f, hp: 200);
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = "攻撃";
        ability.Power = 1000f; // StopHpを大きく上回る大ダメージ(BattleLoop_TestのHPストッパー検証と同じ)
        ability.AttackCount = 1;
        ability.Target = enemyCount > 1 ? AbilityTarget.All : AbilityTarget.Single;
        _created.Add(ability);
        attackerAsset.Abilities = new List<AbilityDataAsset> { ability };

        var allyAsset = CreatePlayerAsset("Ally", speed: 1f, hp: 300);

        var condition = ScriptableObject.CreateInstance<StubReleaseCondition>();
        condition.Result = scenario != Scenario.NoRelease;
        _created.Add(condition);

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            enemyAsset.HpStoppers = secondStage
                ? new List<HpStopperSetting>
                {
                    new HpStopperSetting { StopHp = 60, ReleaseConditions = new[] { condition }, ActivationMessage = "1段目発動", ReleaseMessage = "1段目解除" },
                    new HpStopperSetting { StopHp = StopHp, ReleaseConditions = new[] { condition }, ActivationMessage = "2段目発動", ReleaseMessage = "2段目解除" },
                }
                : new List<HpStopperSetting> { new HpStopperSetting { StopHp = StopHp, ReleaseConditions = new[] { condition }, ActivationMessage = $"発動{i}", ReleaseMessage = $"解除{i}" } };
            EnsureId(enemyAsset);
            _created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(attackerAsset, 0), new PlayerDataPositionPair(allyAsset, 1) },
            enemyPairs);

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var battleMenuManager = new BattleMenuManager();
        var abilityMotionState = new AbilityMotionState();
        var noticeState = new HpStopperReleaseNoticeState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, new SpecialParameterManager(), new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState, null, null), noticeState, new TotalDamagePopupState());

        var attacker = battleMemberManager.Characters.First(c => c.Name == "Attacker");
        var ally = battleMemberManager.Characters.First(c => c.Name == "Ally");
        attacker.SetCurrentHp(50);
        ally.SetCurrentHp(10);

        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        foreach (var enemy in enemies)
        {
            if (secondStage)
            {
                // 1段目は前の手番で解除済みとし、2段目をアクティブにする(HpStopperManager.CommitPendingReleasesの差し替えと同じ状態)
                enemy.HpStopper = enemy.HpStopperQueue.Dequeue();
            }
            if (scenario == Scenario.ActivationOnly) continue;

            // 前の手番で発動し、発動通知も済んでいる状態にする
            enemy.SetCurrentHp(StopHp);
            enemy.HpStopper.TryActivate();
            enemy.HpStopper.ConsumePendingActivationNotice();
        }

        Assert.IsTrue(attacker.IsAlive && ally.IsAlive && enemies.All(e => e.IsAlive), "フィクスチャの前提: 全員が生存しているはず");

        return new FullHealBattle
        {
            BattleLoop = battleLoop,
            BattleMenuManager = battleMenuManager,
            TurnManager = turnManager,
            AbilityMotionState = abilityMotionState,
            NoticeState = noticeState,
            Attacker = attacker,
            Ally = ally,
            Enemies = enemies,
        };
    }

    PlayerDataAsset CreatePlayerAsset(string name, float speed, int hp)
    {
        var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        asset.Name = name;
        asset.Speed = speed;
        asset.HP = hp;
        EnsureId(asset);
        _created.Add(asset);
        return asset;
    }

    // Attackerの手番でアビリティを選び、攻撃のモーション(1ヒット)を最後まで再生する
    static void PlayAttack(FullHealBattle battle)
    {
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
    }

    static List<AbilityMotionRequest> SubscribeRequests(FullHealBattle battle)
    {
        var requests = new List<AbilityMotionRequest>();
        battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);
        return requests;
    }

    // 全回復の要求か(内訳がすべて回復量FullHealAmountの回復)。攻撃の要求と区別するために使う
    static bool IsFullHealRequest(AbilityMotionRequest request)
    {
        var damages = request.Hits.SelectMany(h => h.TargetDamages).ToList();
        return damages.Count > 0 && damages.All(td => td.IsHeal && td.Damage == HpStopperManager.FullHealAmount);
    }

    // 戻り値を外部から制御できるテスト用の解除条件
    class StubReleaseCondition : HpStopperReleaseCondition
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
}
