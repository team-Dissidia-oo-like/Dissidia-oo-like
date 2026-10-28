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

// 手番の最初(トラップの後・行動の前)にBattleLoopが風の恵みの回復を発動し、演出の終わりを待ってから行動することを検証する。
// 根拠: チケット#319 実装方針「期待される挙動 > BattleLoop」(BattleLoop_Trap_Testと同じ作法)
// 前提(実装方針のシグネチャ):
// - BattleLoopのコンストラクタは変更なし(TurnStartHealExecutorはstaticクラスとしてBattleLoopから直接呼ばれる)
// - 回復の要求の AbilityName は風の恵みの名前、ActorId は付与者のId、ヒット内訳は手番のキャラへの回復(IsHeal)
// フィクスチャは実際のゲームと同じ前提で用意する。付与者(Healer)・手番のキャラ・敵は実在し、いずれもHPが残って生存している。
// EditModeではUniTask.Yield(手番の終わりの次の周回)が進まないため、2回目以降の手番は検証できない。
// 「4回の手番で4回回復し、5回目は回復しない」は、TurnStartHealExecutor_Test側(持続ターンが残っている間は回復する/切れたら回復しない)と、
// ここでの「回復では持続ターンが減らず、手番の終わりに減る」の組み合わせで確認する。
public class BattleLoop_TurnStartHeal_Test
{
    const string HealName = "風の恵み";
    const string TrapName = "（トラップ）サンダークレイモア";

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
            UnityEngine.Object.DestroyImmediate(obj);
        }
    }

    // 風の恵みを持つプレイヤーの手番が来ると、行動の前に回復の要求がAbilityMotionStateへ出される(行為者は付与者、アビリティ名は風の恵み、回復ヒット)
    [Test]
    public async Task RunAsync_手番の最初に回復の要求が出る()
    {
        var battle = CreatePlayerTurn(withHeal: true);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);

        Assert.AreEqual(1, requests.Count);
        Assert.AreEqual(battle.Healer.Id, requests[0].ActorId);
        Assert.AreEqual(HealName, requests[0].AbilityName);
        var targetDamage = requests[0].Hits[0].TargetDamages.Single();
        Assert.AreSame(battle.Player, targetDamage.Target);
        Assert.IsTrue(targetDamage.IsHeal);
        Assert.AreEqual(10, targetDamage.Damage, "付与者のAttack20 × 0.5 = 10のはず");

        await CancelAndAwait(runTask, cts);
    }

    // 回復の要求が出た時点では、まだアビリティ選択は始まらない
    [Test]
    public async Task RunAsync_回復の要求の時点ではアビリティ選択が始まっていない()
    {
        var battle = CreatePlayerTurn(withHeal: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);

        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count);

        await CancelAndAwait(runTask, cts);
    }

    // 回復の演出が終わる(NotifyMotionFinished)までは、ヒット(NotifyHit)だけではアビリティ選択が始まらない
    [Test]
    public async Task RunAsync_回復の演出が終わるまで行動が始まらない()
    {
        var battle = CreatePlayerTurn(withHeal: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "回復の演出が終わるまではアビリティ選択は始まらないはず");

        await CancelAndAwait(runTask, cts);
    }

    // 回復の演出が終わった後、通常どおり行動(アビリティ選択)が始まる
    [Test]
    public async Task RunAsync_回復の演出が終わったら行動が始まる()
    {
        var battle = CreatePlayerTurn(withHeal: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(1, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "回復の演出が終わったらアビリティ選択が始まるはず");
    }

    // 回復はヒット(NotifyHit)の時点で手番のキャラのHPに反映される(ヒット前は増えていない)
    [Test]
    public async Task RunAsync_回復はヒットの時点でHPに反映される()
    {
        var battle = CreatePlayerTurn(withHeal: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(100, battle.Player.CurrentHp.CurrentValue, "事前条件: ヒット前はHPが増えていないはず");

        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(110, battle.Player.CurrentHp.CurrentValue);

        battle.AbilityMotionState.NotifyMotionFinished();
        await CancelAndAwait(runTask, cts);
    }

    // 回復量が最大HPを超える場合は、最大HPで頭打ちになる(HP195 + 10 → 200)
    [Test]
    public async Task RunAsync_回復は最大HPで頭打ちになる()
    {
        var battle = CreatePlayerTurn(withHeal: true, playerHp: 195);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(200, battle.Player.CurrentHp.CurrentValue);

        battle.AbilityMotionState.NotifyMotionFinished();
        await CancelAndAwait(runTask, cts);
    }

    // HPが満タンでも回復の要求を1件出し、ヒット内訳の量は計算値(10)のまま。HPは変わらない
    [Test]
    public async Task RunAsync_HPが満タンでも要求を出し量は計算値のままでHPは変わらない()
    {
        var battle = CreatePlayerTurn(withHeal: true, playerHp: 200);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);
        var notified = new List<AbilityHitTargetDamage>();
        using var hitSubscription = battle.AbilityMotionState.OnHit.Subscribe(damages => notified.AddRange(damages));

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "満タンでも要求は出るはず");
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(200, battle.Player.CurrentHp.CurrentValue);
        var hit = notified.Single();
        Assert.IsTrue(hit.IsHeal);
        Assert.AreEqual(10, hit.Damage, "通知される量は計算値のままのはず");

        battle.AbilityMotionState.NotifyMotionFinished();
        await CancelAndAwait(runTask, cts);
    }

    // 回復の演出が終わるまで行動が始まらないのは満タンでも同じ(要求を出して終了を待つ)
    [Test]
    public async Task RunAsync_HPが満タンでも演出が終わったら行動が始まる()
    {
        var battle = CreatePlayerTurn(withHeal: true, playerHp: 200);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件: 演出が終わるまでは行動が始まらないはず");
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(1, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count);
    }

    // 付与者が戦闘不能でも、そのときのAttackで回復する(手番はそのまま回復から始まる)
    [Test]
    public async Task RunAsync_付与者が戦闘不能でも回復する()
    {
        var battle = CreatePlayerTurn(withHeal: true);
        battle.Healer.SetCurrentHp(0);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count);
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(110, battle.Player.CurrentHp.CurrentValue);

        battle.AbilityMotionState.NotifyMotionFinished();
        await CancelAllowingCompletion(runTask, cts);
    }

    // トラップと風の恵みの両方がある手番では、トラップ、風の恵みの順に要求が出る(トラップの演出が終わるまで回復は要求しない)
    [Test]
    public async Task RunAsync_トラップの後に風の恵みの要求が出る()
    {
        var battle = CreatePlayerTurn(withHeal: true, withTrap: true);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "事前条件: 最初はトラップだけが要求されるはず");
        battle.AbilityMotionState.NotifyHit();
        Assert.AreEqual(1, requests.Count, "トラップの演出が終わるまでは回復を要求しないはず");
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        CollectionAssert.AreEqual(new[] { TrapName, HealName }, requests.Select(r => r.AbilityName).ToArray());
    }

    // トラップと風の恵みの両方がある手番では、回復の演出が終わるまで行動が始まらない
    [Test]
    public async Task RunAsync_トラップと風の恵みの演出が終わるまで行動が始まらない()
    {
        var battle = CreatePlayerTurn(withHeal: true, withTrap: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        // トラップの演出
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
        // 回復のヒットまで
        battle.AbilityMotionState.NotifyHit();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "回復の演出が終わるまではアビリティ選択は始まらないはず");
    }

    // トラップを受けた後に回復する: HP100 → トラップ(10×0.7=7)で93 → 回復(+10)で103
    [Test]
    public async Task RunAsync_トラップのダメージの後に回復が反映される()
    {
        var battle = CreatePlayerTurn(withHeal: true, withTrap: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        Assert.AreEqual(93, battle.Player.CurrentHp.CurrentValue, "事前条件: トラップのダメージが反映されているはず");
        battle.AbilityMotionState.NotifyMotionFinished();
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(103, battle.Player.CurrentHp.CurrentValue);

        battle.AbilityMotionState.NotifyMotionFinished();
        await CancelAndAwait(runTask, cts);
    }

    // トラップで倒れたら、回復の要求は出ず、行動(アビリティ選択)も飛ばす
    [Test]
    public async Task RunAsync_トラップで倒れたら回復も行動も飛ばす()
    {
        var battle = CreatePlayerTurn(withHeal: true, withTrap: true, trapBasePower: 1000f);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        Assert.IsFalse(battle.Player.IsAlive, "事前条件: トラップで倒れているはず");
        CollectionAssert.AreEqual(new[] { TrapName }, requests.Select(r => r.AbilityName).ToArray(), "倒れたら回復の要求は出ないはず");
        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "倒れたら行動しないはず");
        Assert.AreNotSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "倒れたら手番を終えてターン順が更新されるはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // 風の恵みの回復では持続ターンが減らない(行動の選択待ちの時点では付けたときのまま)
    [Test]
    public async Task RunAsync_回復では持続ターンが減らない()
    {
        var battle = CreatePlayerTurn(withHeal: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(4, battle.StatusEffectManager.GetActiveEffects(battle.Player.Id).Single().RemainingTurns);
    }

    // 風の恵みの持続ターンは、手番の終わり(行動の後)に1減る(付いたままでも他の効果と同じ)
    [Test]
    public async Task RunAsync_風の恵みの持続ターンは手番の終わりに1減る()
    {
        var battle = CreatePlayerTurn(withHeal: true);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        // 回復の演出
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
        // 手番のキャラ自身の行動
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(3, battle.StatusEffectManager.GetActiveEffects(battle.Player.Id).Single().RemainingTurns);
    }

    // 風の恵みが無いキャラの手番では、行動の前に何も要求されずにアビリティ選択が始まる
    [Test]
    public async Task RunAsync_風の恵みが無ければ要求を出さずに行動が始まる()
    {
        var battle = CreatePlayerTurn(withHeal: false);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);

        Assert.AreEqual(0, requests.Count);
        Assert.AreEqual(1, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count);

        await CancelAndAwait(runTask, cts);
    }

    // 敵の手番で風の恵みを持つ場合も同じ経路で動く: 回復の演出が終わった後に敵の行動(アビリティ)が要求される
    [Test]
    public async Task RunAsync_敵の手番でも回復の後に行動する()
    {
        var battle = CreateEnemyTurnWithHeal();
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "事前条件: 回復の演出が終わるまでは敵は行動しないはず");
        Assert.AreEqual(HealName, requests[0].AbilityName);
        Assert.AreEqual(battle.Healer.Id, requests[0].ActorId);
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(110, battle.Enemy.CurrentHp.CurrentValue, "敵のHPも回復するはず");

        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(battle.Enemy.Id, requests[1].ActorId, "2つ目の要求は手番の敵自身の行動のはず");
    }

    class HealBattle
    {
        public BattleLoop BattleLoop;
        public BattleMenuManager BattleMenuManager;
        public TurnManager TurnManager;
        public StatusEffectManager StatusEffectManager;
        public AbilityMotionState AbilityMotionState;
        public CharacterStatus Player;  // 風の恵みが付いている手番のキャラ(プレイヤー)
        public CharacterStatus Healer;  // 風の恵みを付けたキャラ(同じ陣営の別のキャラ。Attack20)
        public CharacterStatus Mage;    // トラップを付けた敵
        public CharacterStatus Enemy;   // 風の恵みが付いている手番のキャラ(敵)
        public IReadOnlyList<CharacterStatus> Characters;
    }

    // 確実に先手を取るプレイヤー1人(HP200のうちplayerHp・単体アビリティ1つ)と、風の恵みを付けた遅い味方(Healer・HP100・Attack20)、
    // トラップを付けた遅い敵(Mage・HP100)を用意する。Healerが生きているので、手番のプレイヤーが倒れても即座に勝敗は決まらない。
    // withHealなら風の恵み(持続4ターン・Healerが付与者)が、withTrapならトラップ(Mageが付与者)が先にPlayerに付く(トラップ→風の恵みの順に付けるが、
    // 発動順は付いた順ではなく「トラップ→風の恵み」の固定)。全員の攻撃力・防御力は0(Healerだけ攻撃力20)なので、トラップの1発は trapBasePower × 0.7
    HealBattle CreatePlayerTurn(bool withHeal, bool withTrap = false, int playerHp = 100, float trapBasePower = 10f)
    {
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 100f;
        playerAsset.HP = 200;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = "攻撃";
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        playerAsset.Abilities = new List<AbilityDataAsset> { ability };

        var healerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        healerAsset.Name = "Healer";
        healerAsset.Speed = 1f;
        healerAsset.HP = 100;
        EnsureId(healerAsset);
        _created.Add(healerAsset);

        var mageAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        mageAsset.Name = "Mage";
        mageAsset.Speed = 10f;
        mageAsset.HP = 100;
        EnsureId(mageAsset);
        _created.Add(mageAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0), new PlayerDataPositionPair(healerAsset, 1) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(mageAsset, 0) });

        var battle = CreateLoop(battleSetupData);
        battle.Player = battle.Characters.First(c => c.Name == "Player");
        battle.Healer = battle.Characters.First(c => c.Name == "Healer");
        battle.Mage = battle.Characters.First(c => c.Name == "Mage");
        battle.Healer.Attack = 20f;
        battle.Player.SetCurrentHp(playerHp);
        Assert.IsTrue(battle.Player.IsAlive && battle.Healer.IsAlive && battle.Mage.IsAlive, "フィクスチャの前提: 手番のキャラ・付与者・敵が生存しているはず");

        if (withTrap)
        {
            battle.StatusEffectManager.TryApply(battle.Player.Id, CreateTrap(TrapName, trapBasePower), battle.Mage);
        }
        if (withHeal)
        {
            battle.StatusEffectManager.TryApply(battle.Player.Id, CreateHealBuff(), battle.Healer);
        }

        return battle;
    }

    // 確実に先手を取る敵1体(HP200のうち100・単体アビリティ1つ・風の恵みが付いている)と、風の恵みを付けた遅い味方の敵(Healer・Attack20)、
    // 遅いプレイヤー1人を用意する
    HealBattle CreateEnemyTurnWithHeal()
    {
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 100f;
        enemyAsset.HP = 200;
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = "敵の攻撃";
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        enemyAsset.Abilities = new List<AbilityDataAsset> { ability };

        var healerAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        healerAsset.Name = "Healer";
        healerAsset.Speed = 1f;
        healerAsset.HP = 100;
        EnsureId(healerAsset);
        _created.Add(healerAsset);

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 10f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0), new EnemyDataPositionPair(healerAsset, 1) });

        var battle = CreateLoop(battleSetupData);
        battle.Enemy = battle.Characters.First(c => c.Name == "Enemy");
        battle.Healer = battle.Characters.First(c => c.Name == "Healer");
        battle.Player = battle.Characters.First(c => c.Name == "Player");
        battle.Healer.Attack = 20f;
        battle.Enemy.SetCurrentHp(100);
        Assert.IsTrue(battle.Enemy.IsAlive && battle.Healer.IsAlive && battle.Player.IsAlive, "フィクスチャの前提: 手番の敵・付与者・プレイヤーが生存しているはず");
        battle.StatusEffectManager.TryApply(battle.Enemy.Id, CreateHealBuff(), battle.Healer);

        return battle;
    }

    HealBattle CreateLoop(BattleSetupData battleSetupData)
    {
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var battleMenuManager = new BattleMenuManager();
        var abilityMotionState = new AbilityMotionState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, new SpecialParameterManager(), new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

        return new HealBattle
        {
            BattleLoop = battleLoop,
            BattleMenuManager = battleMenuManager,
            TurnManager = turnManager,
            StatusEffectManager = statusEffectManager,
            AbilityMotionState = abilityMotionState,
            Characters = battleMemberManager.Characters,
        };
    }

    // 持続4ターン・枠なしの風の恵み(倍率0.5・素早さ+10は既定値)
    TurnStartHealBuffDataAsset CreateHealBuff()
    {
        var asset = ScriptableObject.CreateInstance<TurnStartHealBuffDataAsset>();
        asset.Name = HealName;
        asset.DurationTurns = 4;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    // 単体(本人だけに当たる)・攻撃回数1・倍率は既定(0.7)のトラップ
    TrapDebuffDataAsset CreateTrap(string name, float basePower)
    {
        var baseAbility = ScriptableObject.CreateInstance<AbilityDataAsset>();
        baseAbility.Name = "1-サンダークレイモア";
        baseAbility.Power = basePower;
        baseAbility.AttackCount = 1;
        baseAbility.Attribute = AttributeType.Thunder;
        baseAbility.AttackType = AttackType.Magic;
        baseAbility.Target = AbilityTarget.Single;
        _created.Add(baseAbility);

        var trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
        trap.Name = name;
        trap.DurationTurns = 3;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.Scope = TrapScope.Self;
        _created.Add(trap);
        return trap;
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

    // キャンセルトークンを発火させて後始末する。倒れたキャラが出るテストでは、キャンセルより先に勝敗判定で
    // 正常終了していてもよい(検証はキャンセル前に済ませている)ため、正常終了も許容する
    static async Task CancelAllowingCompletion(UniTask<BattleResult> runTask, CancellationTokenSource cts)
    {
        cts.Cancel();
        try
        {
            await runTask;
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
