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

// 絶対の大魔導士(TrapTriggerBuffDataAsset)を持つキャラがトラップの付いた敵を攻撃したとき、
// BattleLoop が攻撃の演出の終わりの後にトラップを誘発する(要求を1つずつ出して終わりを待つ)ことの検証。
// 根拠: チケット#324の実装方針「追加・変更するもの 5.」「期待される挙動(テストの観点) - BattleLoop」
// 実装方針に無い前提(シグネチャの細部):
// - BattleLoopのコンストラクタは変更なし(TotalDamagePopupState を含む既存の11引数のまま)
// - 誘発の要求の AbilityName はトラップの名前、ActorId はトラップを付けたキャラ(Source)の Id
// - 絶対の大魔導士は StatusEffectManager.TryApply で使用者に付けて「持っている」状態にする
// EditModeではUniTask.Yield(手番の終わりの次の周回)が進まないため、2回目の手番は検証できない。
public class BattleLoop_TrapTrigger_Test
{
    const string AttackName = "攻撃";
    const string EnemyAttackName = "敵の攻撃";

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

    // フィクスチャが実際のゲームと同じ前提(使用者・トラップの付与者・対象が実在し生存している)であることの確認
    [Test]
    public void フィクスチャ_使用者と付与者と対象が実在し生存している()
    {
        var battle = CreatePlayerTurn(enemyCount: 2);

        Assert.IsNotNull(battle.Player);
        Assert.AreEqual(2, battle.Enemies.Count);
        Assert.IsTrue(battle.Characters.All(c => c.IsAlive));
        Assert.IsFalse(string.IsNullOrEmpty(battle.Player.Id));
    }

    // ---- 誘発の基本 ----

    // 絶対の大魔導士の使用者がトラップ付きの敵を攻撃すると、攻撃の演出の終わりの後にトラップの要求が出る(攻撃の要求 → トラップの要求の順)
    [Test]
    public async Task RunAsync_攻撃の後にトラップの要求が出る()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);

        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(AttackName, requests[0].AbilityName);
        Assert.AreEqual("（トラップ）サンダークレイモア", requests[1].AbilityName);
        Assert.AreEqual(battle.Player.Id, requests[1].ActorId, "トラップを付けたキャラが行為者のはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // 攻撃の演出が終わるまでは、トラップの要求は出ない
    [Test]
    public async Task RunAsync_攻撃の演出が終わるまでトラップの要求は出ない()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        battle.AbilityMotionState.NotifyHit();

        Assert.AreEqual(1, requests.Count, "NotifyMotionFinishedの前はまだ攻撃の要求だけのはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // バフの無い使用者の攻撃では、トラップが付いていても要求は攻撃の1つだけ
    [Test]
    public async Task RunAsync_バフが無ければ誘発しない()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);

        Assert.AreEqual(1, requests.Count);

        await CancelAllowingCompletion(runTask, cts);
    }

    // 絶対の大魔導士を持っていても、対象にトラップが無ければ要求は攻撃の1つだけ
    [Test]
    public async Task RunAsync_対象にトラップが無ければ誘発しない()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);

        Assert.AreEqual(1, requests.Count);

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 合計ダメージポップアップ ----

    // 合計ダメージポップアップが表示中のあいだは誘発の要求を出さず、消えた時点で出す
    [Test]
    public async Task RunAsync_ポップアップが表示中は消えるまで誘発の要求を出さない()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        battle.TotalDamagePopupState.NotifySpawned();
        FinishCurrentMotion(battle);

        Assert.AreEqual(1, requests.Count, "ポップアップが表示中のあいだは誘発の要求を出さないはず");

        battle.TotalDamagePopupState.NotifyDisappeared();

        Assert.AreEqual(2, requests.Count, "ポップアップが消えたら誘発の要求を出すはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 複数の誘発 ----

    // 1体に2種類のトラップが付いていれば、両方が付いた順に1つずつ要求され、前の演出が終わるまで次は出ない
    [Test]
    public async Task RunAsync_2種類のトラップは付いた順に1つずつ要求される()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）コメット", TrapScope.AllOfTeam);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);

        Assert.AreEqual(2, requests.Count, "1つ目の誘発の演出が終わるまで2つ目は出ないはず");

        FinishCurrentMotion(battle);

        CollectionAssert.AreEqual(
            new[] { AttackName, "（トラップ）コメット", "（トラップ）サンダークレイモア" },
            requests.Select(r => r.AbilityName).ToArray());

        await CancelAllowingCompletion(runTask, cts);
    }

    // 全体攻撃で、コメットが付いた敵が3体なら、敵ごとに3回発動する(1つずつ、前の終わりを待って)
    [Test]
    public async Task RunAsync_全体攻撃ではトラップの付いた敵ごとに発動する()
    {
        var battle = CreatePlayerTurn(enemyCount: 3, abilityTarget: AbilityTarget.All);
        GiveTrapTriggerBuff(battle, battle.Player);
        foreach (var enemy in battle.Enemies)
        {
            ApplyTrap(battle, enemy, "（トラップ）コメット", TrapScope.AllOfTeam);
        }
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);
        Assert.AreEqual(2, requests.Count);
        FinishCurrentMotion(battle);
        Assert.AreEqual(3, requests.Count);
        FinishCurrentMotion(battle);
        Assert.AreEqual(4, requests.Count);
        FinishCurrentMotion(battle);

        Assert.AreEqual(4, requests.Count, "攻撃1 + コメット3回で、それ以上は増えないはず");
        Assert.AreEqual(3, requests.Count(r => r.AbilityName == "（トラップ）コメット"));

        await CancelAllowingCompletion(runTask, cts);
    }

    // 全体攻撃で、トラップの付いた敵が2体・付いていない敵が1体なら、発動は付いている敵ぶんの2回だけ
    [Test]
    public async Task RunAsync_全体攻撃でもトラップの無い敵のぶんは発動しない()
    {
        var battle = CreatePlayerTurn(enemyCount: 3, abilityTarget: AbilityTarget.All);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        ApplyTrap(battle, battle.Enemies[1], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);
        FinishCurrentMotion(battle);
        FinishCurrentMotion(battle);

        Assert.AreEqual(3, requests.Count, "攻撃1 + 誘発2回のはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 誘発の結果 ----

    // 誘発のダメージは、誘発の演出のヒット(NotifyHit)の時点で敵のHPに反映される
    [Test]
    public async Task RunAsync_誘発のダメージはヒットの時点でHPに反映される()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア", basePower: 100f);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);
        // 攻撃の10ダメージ分だけ減っている
        Assert.AreEqual(190, battle.Enemies[0].CurrentHp.CurrentValue, "事前条件: 誘発のヒット前は攻撃のダメージ分だけ減っているはず");

        battle.AbilityMotionState.NotifyHit();

        // 100 × 0.7 = 70
        Assert.AreEqual(120, battle.Enemies[0].CurrentHp.CurrentValue);

        await CancelAllowingCompletion(runTask, cts);
    }

    // 誘発した後もトラップは付いたまま(解除されず、RemainingTurns も変わらない)
    [Test]
    public async Task RunAsync_誘発してもトラップは付いたまま()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア", duration: 3);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);
        FinishCurrentMotion(battle);

        var traps = battle.StatusEffectManager.GetActiveEffects(battle.Enemies[0].Id).Where(e => e.Asset is TrapDebuffDataAsset).ToList();
        Assert.AreEqual(1, traps.Count);
        Assert.AreEqual(3, traps[0].RemainingTurns);

        await CancelAllowingCompletion(runTask, cts);
    }

    // 誘発で倒れた敵のトラップは、後続の予約があっても発動しない
    [Test]
    public async Task RunAsync_誘発で倒れた敵の後続のトラップは発動しない()
    {
        var battle = CreatePlayerTurn(enemyCount: 2, enemyHp: 100);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア", basePower: 1000f);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）コメット");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);
        Assert.AreEqual(2, requests.Count, "事前条件: 1つ目の誘発が出ている");
        FinishCurrentMotion(battle);

        Assert.IsFalse(battle.Enemies[0].IsAlive, "事前条件: 1つ目の誘発で倒れているはず");
        CollectionAssert.AreEqual(new[] { AttackName, "（トラップ）サンダークレイモア" }, requests.Select(r => r.AbilityName).ToArray());

        await CancelAllowingCompletion(runTask, cts);
    }

    // 誘発の要求を出した結果として、新たなトラップの誘発は起きない(要求の数が増えない)
    [Test]
    public async Task RunAsync_誘発が別の誘発を呼ばない()
    {
        var battle = CreatePlayerTurn(enemyCount: 2);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        // 誘発の対象外の敵にもトラップを付けておく(誘発が連鎖するなら、これも発動してしまう)
        ApplyTrap(battle, battle.Enemies[1], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);
        FinishCurrentMotion(battle);

        Assert.AreEqual(2, requests.Count, "攻撃1 + 誘発1で、それ以上は増えないはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // 誘発の演出が終わった後に手番の終わりを通り、使用者のバフの持続ターンが1減る(誘発の演出の途中ではまだ減らない)
    [Test]
    public async Task RunAsync_誘発の後に手番の終わりを通る()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        battle.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        FinishCurrentMotion(battle);
        Assert.AreEqual(5, RemainingTurnsOfTrapTriggerBuff(battle), "事前条件: 誘発の演出の途中では手番はまだ終わっていないはず");
        FinishCurrentMotion(battle);

        Assert.AreEqual(4, RemainingTurnsOfTrapTriggerBuff(battle));

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 手番の最初のトラップ(既存)との関係 ----

    // 手番の最初のトラップの発動からは誘発が起きない(要求は手番の最初のトラップの1つだけで、他の敵のトラップは発動しない)
    [Test]
    public async Task RunAsync_手番の最初のトラップからは誘発しない()
    {
        var battle = CreatePlayerTurn(enemyCount: 1);
        GiveTrapTriggerBuff(battle, battle.Player);
        // 手番の最初に発動する、使用者自身に付いたトラップ(付与者は敵)
        battle.StatusEffectManager.TryApply(battle.Player.Id, CreateTrap("（トラップ）手番の最初", TrapScope.Self, 10f, 3), battle.Enemies[0]);
        // 敵のトラップ(誘発が起きるならこれが発動してしまう)
        ApplyTrap(battle, battle.Enemies[0], "（トラップ）サンダークレイモア");
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "事前条件: 手番の最初のトラップが出ているはず");
        FinishCurrentMotion(battle);

        Assert.AreEqual(1, requests.Count, "手番の最初のトラップから誘発は起きないはず");
        Assert.AreEqual(1, battle.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "続けて通常どおり行動の選択が始まるはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 敵の手番 ----

    // 敵が絶対の大魔導士を持っているときも、敵の攻撃の後にプレイヤーに付いたトラップが誘発される(バフの持ち主で判定する)
    [Test]
    public async Task RunAsync_敵の手番でも攻撃の後に誘発する()
    {
        var battle = CreateEnemyTurn();
        GiveTrapTriggerBuff(battle, battle.Enemies[0]);
        ApplyTrap(battle, battle.Player, "（トラップ）サンダークレイモア", source: battle.Enemies[0]);
        var requests = new List<AbilityMotionRequest>();
        using var subscription = battle.AbilityMotionState.OnMotionRequested.Subscribe(requests.Add);

        using var cts = new CancellationTokenSource();
        var runTask = battle.BattleLoop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "事前条件: 敵が攻撃しているはず");
        FinishCurrentMotion(battle);

        CollectionAssert.AreEqual(new[] { EnemyAttackName, "（トラップ）サンダークレイモア" }, requests.Select(r => r.AbilityName).ToArray());

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- fixture ----

    class TrigBattle
    {
        public BattleLoop BattleLoop;
        public BattleMenuManager BattleMenuManager;
        public StatusEffectManager StatusEffectManager;
        public AbilityMotionState AbilityMotionState;
        public TotalDamagePopupState TotalDamagePopupState;
        public CharacterStatus Player;
        public List<CharacterStatus> Enemies;
        public IReadOnlyList<CharacterStatus> Characters;
    }

    // 演出のヒットを通知してから終わりを通知する(AbilityMotionState は1度に1つの要求が前提)
    static void FinishCurrentMotion(TrigBattle battle)
    {
        battle.AbilityMotionState.NotifyHit();
        battle.AbilityMotionState.NotifyMotionFinished();
    }

    void GiveTrapTriggerBuff(TrigBattle battle, CharacterStatus character)
    {
        var buff = ScriptableObject.CreateInstance<TrapTriggerBuffDataAsset>();
        buff.Name = "絶対の大魔導士";
        buff.DurationTurns = 5;
        buff.Frame = EffectFrame.Gold;
        _created.Add(buff);
        Assert.IsTrue(battle.StatusEffectManager.TryApply(character.Id, buff, character), "前提: 絶対の大魔導士が付いている");
    }

    int RemainingTurnsOfTrapTriggerBuff(TrigBattle battle) =>
        battle.StatusEffectManager.GetActiveEffects(battle.Player.Id).Single(e => e.Asset is TrapTriggerBuffDataAsset).RemainingTurns;

    // トラップを付けたキャラ(Source)は、既定では使用者(プレイヤー)。実在し生存している
    void ApplyTrap(TrigBattle battle, CharacterStatus bearer, string name, TrapScope scope = TrapScope.Self, float basePower = 10f, int duration = 3, CharacterStatus source = null)
    {
        var trap = CreateTrap(name, scope, basePower, duration);
        Assert.IsTrue(battle.StatusEffectManager.TryApply(bearer.Id, trap, source ?? battle.Player), "前提: トラップが付いている");
    }

    // 確実に先手を取るプレイヤー(HP200・攻撃アビリティ1つ)と、enemyCount体の敵(HP enemyHp)を用意する。
    // 控えのプレイヤーは、使用者が倒れても即座に勝敗が決まらないようにするため。全員の攻撃力・防御力は0
    TrigBattle CreatePlayerTurn(int enemyCount, AbilityTarget abilityTarget = AbilityTarget.Single, int enemyHp = 200)
    {
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 100f;
        playerAsset.HP = 200;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = AttackName;
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = abilityTarget;
        _created.Add(ability);
        playerAsset.Abilities = new List<AbilityDataAsset> { ability };

        var reserveAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        reserveAsset.Name = "Reserve";
        reserveAsset.Speed = 1f;
        reserveAsset.HP = 100;
        EnsureId(reserveAsset);
        _created.Add(reserveAsset);

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            enemyAsset.Speed = 10f;
            enemyAsset.HP = enemyHp;
            EnsureId(enemyAsset);
            _created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0), new PlayerDataPositionPair(reserveAsset, 1) },
            enemyPairs);

        var battle = CreateLoop(battleSetupData);
        battle.Player = battle.Characters.First(c => c.Name == "Player");
        battle.Enemies = battle.Characters.Where(c => c.Team == CharacterTeam.Enemy).OrderBy(c => c.Name).ToList();
        return battle;
    }

    // 確実に先手を取る敵1体(HP200・単体アビリティ1つ)と、攻撃される側のプレイヤー(HP200)を用意する
    TrigBattle CreateEnemyTurn()
    {
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy0";
        enemyAsset.Speed = 100f;
        enemyAsset.HP = 200;
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = EnemyAttackName;
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        _created.Add(ability);
        enemyAsset.Abilities = new List<AbilityDataAsset> { ability };

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 10f;
        playerAsset.HP = 200;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battle = CreateLoop(battleSetupData);
        battle.Player = battle.Characters.First(c => c.Name == "Player");
        battle.Enemies = battle.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        return battle;
    }

    TrigBattle CreateLoop(BattleSetupData battleSetupData)
    {
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var battleMenuManager = new BattleMenuManager();
        var abilityMotionState = new AbilityMotionState();
        var totalDamagePopupState = new TotalDamagePopupState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, new SpecialParameterManager(), new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), totalDamagePopupState);

        return new TrigBattle
        {
            BattleLoop = battleLoop,
            BattleMenuManager = battleMenuManager,
            StatusEffectManager = statusEffectManager,
            AbilityMotionState = abilityMotionState,
            TotalDamagePopupState = totalDamagePopupState,
            Characters = battleMemberManager.Characters,
        };
    }

    // 単体(Self)または全体(AllOfTeam)・攻撃回数1・倍率は既定(0.7)のトラップ
    TrapDebuffDataAsset CreateTrap(string name, TrapScope scope, float basePower, int duration)
    {
        var baseAbility = ScriptableObject.CreateInstance<AbilityDataAsset>();
        baseAbility.Name = name + "の元のアビリティ";
        baseAbility.Power = basePower;
        baseAbility.AttackCount = 1;
        baseAbility.Attribute = AttributeType.Thunder;
        baseAbility.AttackType = AttackType.Magic;
        baseAbility.Target = scope == TrapScope.Self ? AbilityTarget.Single : AbilityTarget.All;
        _created.Add(baseAbility);

        var trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
        trap.Name = name;
        trap.DurationTurns = duration;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.Scope = scope;
        _created.Add(trap);
        return trap;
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
