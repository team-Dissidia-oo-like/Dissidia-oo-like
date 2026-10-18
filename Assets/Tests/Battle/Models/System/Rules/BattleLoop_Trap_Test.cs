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

// 手番の最初にBattleLoopがトラップを発動し、演出の終わりを待ってから行動する(倒れたら行動を飛ばす)ことを、
// 設計書(Spec-Documents システム/状態効果/トラップ.md・システム/ターン進行.md・設計判断/状態効果/トラップ.md D-159)に沿って検証する。
// 設計書に無い前提(シグネチャの細部):
// - BattleLoopのコンストラクタは変更なし(TrapExecutorはstaticクラスとしてBattleLoopから直接呼ばれる)
// - StatusEffectManager.TryApply(string characterId, StatusEffectDataAsset effect, CharacterStatus source = null)
// - TrapDebuffDataAsset のフィールドは BaseAbility・PowerMultiplier(既定0.7)・AttackCount(既定1)・Scope(TrapScope)・EffectPrefab
// - トラップの要求の AbilityName はトラップの名前
// EditModeではUniTask.Yield(手番の終わりの次の周回)が進まないため、2回目の手番は検証できない。
// 「持続中は手番ごとに発動する」はTrapExecutor_Test側(持続ターンが残っている間は発動する)と、
// ここでの「発動では持続ターンが減らず、手番の終わりに減る」の組み合わせで確認する。
public class BattleLoop_Trap_Test
{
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

    // トラップが付いたキャラの手番が来ると、行動の前にトラップの要求がAbilityMotionStateへ出される(行為者はトラップを付けたキャラ)
    [Test]
    public async Task RunAsync_手番の最初にトラップの要求が出る()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);

        Assert.AreEqual(1, requests.Count);
        Assert.AreEqual(TrapName + "0", requests[0].AbilityName);
        Assert.AreEqual(battle.Mage.Id, requests[0].ActorId);

        await CancelAndAwait(runTask, cts);
    }

    // トラップの演出が終わる(OnMotionFinished)までは、手番のキャラの行動(アビリティ選択)が始まらない
    [Test]
    public async Task RunAsync_トラップの演出が終わるまで行動が始まらない()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "トラップの演出が終わるまではアビリティ選択は始まらないはず");

        await CancelAndAwait(runTask, cts);
    }

    // トラップの演出が終わった後、生きていれば通常どおり行動(アビリティ選択)が始まる
    [Test]
    public async Task RunAsync_トラップの演出が終わったら行動が始まる()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(1, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "トラップの演出が終わったらアビリティ選択が始まるはず");
    }

    // トラップのダメージは、演出のヒット(NotifyHit)の時点で手番のキャラのHPに反映される
    [Test]
    public async Task RunAsync_トラップのダメージはヒットの時点でHPに反映される()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1, trapBasePower: 100f);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(200, battle.Player.CurrentHp.CurrentValue, "事前条件: ヒット前はHPが減っていないはず");

        battle.AbilityMotionState.NotifyHit();

        // 100 × 0.7 = 70
        Assert.AreEqual(130, battle.Player.CurrentHp.CurrentValue);

        battle.AbilityMotionState.NotifyMotionFinished();
        await CancelAndAwait(runTask, cts);
    }

    // トラップが2つ付いていれば、1つ目の演出が終わるまでは2つ目を要求しない(AbilityMotionStateは1度に1つの要求が前提)
    [Test]
    public async Task RunAsync_複数のトラップは前の演出が終わるまで次を要求しない()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 2);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(1, requests.Count, "1つ目の演出が終わるまでは2つ目を要求しないはず");

        await CancelAndAwait(runTask, cts);
    }

    // トラップが2つ付いていれば、1つ目の演出が終わった後に2つ目が付いた順で要求される
    [Test]
    public async Task RunAsync_複数のトラップは付いた順に1つずつ要求される()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 2);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        CollectionAssert.AreEqual(new[] { TrapName + "0", TrapName + "1" }, requests.Select(r => r.AbilityName).ToArray());
    }

    // トラップが2つ付いていれば、2つ目の演出が終わるまでは行動(アビリティ選択)が始まらない
    [Test]
    public async Task RunAsync_全てのトラップの演出が終わるまで行動が始まらない()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 2);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
        battle.AbilityMotionState.NotifyHit();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "2つ目のトラップの演出が終わるまではアビリティ選択は始まらないはず");
    }

    // トラップで倒れたキャラは、その手番の行動(アビリティ選択)をしない
    [Test]
    public async Task RunAsync_トラップで倒れたキャラは行動しない()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1, trapBasePower: 1000f);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        Assert.IsFalse(battle.Player.IsAlive, "事前条件: トラップで倒れているはず");
        Assert.AreNotSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "事前条件: 演出の終わりの後の処理が進んでいるはず");
        Assert.AreEqual(0, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "トラップで倒れたキャラはアビリティ選択をしないはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // トラップで倒れたキャラの手番は、行動を待たずにそのまま終わる(EndTurnが呼ばれ、ターン順が更新される)
    [Test]
    public async Task RunAsync_トラップで倒れたら手番を終える()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1, trapBasePower: 1000f);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        Assert.AreNotSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "倒れたら行動を待たずにEndTurnが呼ばれるはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // トラップが発動しても持続ターンは減らない(行動の選択待ちの時点では付けたときのまま)
    [Test]
    public async Task RunAsync_トラップの発動では持続ターンが減らない()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1, duration: 3);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(3, battle.StatusEffectManager.GetActiveEffects(battle.Player.Id).Single().RemainingTurns);
    }

    // トラップの持続ターンは、トラップが付いたキャラの手番の終わり(行動の後)に1減る
    [Test]
    public async Task RunAsync_トラップの持続ターンは手番の終わりに1減る()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 1, duration: 3);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        // トラップの演出
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
        // 手番のキャラ自身の行動
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(2, battle.StatusEffectManager.GetActiveEffects(battle.Player.Id).Single().RemainingTurns);
    }

    // トラップが付いていないキャラの手番では、行動の前に何も要求されずにアビリティ選択が始まる
    [Test]
    public async Task RunAsync_トラップが無ければ要求を出さずに行動が始まる()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 0);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);

        Assert.AreEqual(0, requests.Count);
        Assert.AreEqual(1, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count);

        await CancelAndAwait(runTask, cts);
    }

    // トラップ以外のデバフだけが付いている手番では、行動の前に何も要求されない
    [Test]
    public async Task RunAsync_トラップ以外のデバフでは要求を出さない()
    {
        var battle = CreatePlayerTurnWithTraps(trapCount: 0);
        var debuff = ScriptableObject.CreateInstance<DebuffDataAsset>();
        debuff.Name = "攻撃力ダウン";
        debuff.DurationTurns = 3;
        _created.Add(debuff);
        battle.StatusEffectManager.TryApply(battle.Player.Id, debuff, battle.Mage);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);

        Assert.AreEqual(0, requests.Count);

        await CancelAndAwait(runTask, cts);
    }

    // 敵の手番でも、トラップの演出が終わった後に敵の行動(アビリティ)が要求される
    [Test]
    public async Task RunAsync_敵の手番でもトラップの後に行動する()
    {
        var battle = CreateEnemyTurnWithTrap();
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "事前条件: トラップの演出が終わるまでは敵は行動しないはず");
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();

        await CancelAndAwait(runTask, cts);

        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(TrapName, requests[0].AbilityName);
        Assert.AreEqual(battle.Enemy.Id, requests[1].ActorId, "2つ目の要求は手番の敵自身の行動のはず");
    }

    class TrapBattle
    {
        public BattleLoop BattleLoop;
        public BattleMenuManager BattleMenuManager;
        public TurnManager TurnManager;
        public StatusEffectManager StatusEffectManager;
        public AbilityMotionState AbilityMotionState;
        public CharacterStatus Player; // トラップが付いている手番のキャラ(プレイヤー)
        public CharacterStatus Mage;   // トラップを付けたキャラ
        public CharacterStatus Enemy;  // トラップが付いている手番のキャラ(敵)
        public IReadOnlyList<CharacterStatus> Characters;
    }

    // 確実に先手を取るプレイヤー1人(HP200・単体アビリティ1つ・トラップがtrapCount個付いている)と、
    // トラップを付けた遅い敵(魔術師役・アビリティなし)、さらに遅い控えのプレイヤー1人を用意する。
    // 控えのプレイヤーは、トラップで手番のプレイヤーが倒れても即座に勝敗が決まらないようにするため。
    // 全員の攻撃力・防御力は0なので、トラップの1発は trapBasePower × 0.7
    TrapBattle CreatePlayerTurnWithTraps(int trapCount, float trapBasePower = 10f, int duration = 3)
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

        var reserveAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        reserveAsset.Name = "Reserve";
        reserveAsset.Speed = 1f;
        reserveAsset.HP = 100;
        EnsureId(reserveAsset);
        _created.Add(reserveAsset);

        var mageAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        mageAsset.Name = "Mage";
        mageAsset.Speed = 10f;
        mageAsset.HP = 100;
        EnsureId(mageAsset);
        _created.Add(mageAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0), new PlayerDataPositionPair(reserveAsset, 1) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(mageAsset, 0) });

        var battle = CreateLoop(battleSetupData);
        battle.Player = battle.Characters.First(c => c.Name == "Player");
        battle.Mage = battle.Characters.First(c => c.Name == "Mage");

        for (var i = 0; i < trapCount; i++)
        {
            battle.StatusEffectManager.TryApply(battle.Player.Id, CreateTrap(TrapName + i, trapBasePower, duration), battle.Mage);
        }

        return battle;
    }

    // 確実に先手を取る敵1体(単体アビリティ1つ・トラップが1つ付いている)と、トラップを付けた遅いプレイヤー(魔術師役)を用意する
    TrapBattle CreateEnemyTurnWithTrap()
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

        var mageAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        mageAsset.Name = "Mage";
        mageAsset.Speed = 10f;
        mageAsset.HP = 100;
        EnsureId(mageAsset);
        _created.Add(mageAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(mageAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battle = CreateLoop(battleSetupData);
        battle.Enemy = battle.Characters.First(c => c.Name == "Enemy");
        battle.Mage = battle.Characters.First(c => c.Name == "Mage");
        battle.StatusEffectManager.TryApply(battle.Enemy.Id, CreateTrap(TrapName, 10f, 3), battle.Mage);

        return battle;
    }

    TrapBattle CreateLoop(BattleSetupData battleSetupData)
    {
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var battleMenuManager = new BattleMenuManager();
        var abilityMotionState = new AbilityMotionState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, new SpecialParameterManager(), new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

        return new TrapBattle
        {
            BattleLoop = battleLoop,
            BattleMenuManager = battleMenuManager,
            TurnManager = turnManager,
            StatusEffectManager = statusEffectManager,
            AbilityMotionState = abilityMotionState,
            Characters = battleMemberManager.Characters,
        };
    }

    // 単体(本人だけに当たる)・攻撃回数1・倍率は既定(0.7)のトラップ
    TrapDebuffDataAsset CreateTrap(string name, float basePower, int duration)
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
        trap.DurationTurns = duration;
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
