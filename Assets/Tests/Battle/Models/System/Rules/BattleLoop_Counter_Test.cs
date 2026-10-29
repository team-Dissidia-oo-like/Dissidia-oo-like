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

// 反撃の再生: BattleLoop が、攻撃者の技のモーションが終わった後に、予約された反撃を1人ずつ再生することの検証。
// 根拠: Spec-Documents(ticket/333、PR #79) システム/アビリティ実行.md「反撃（カウンター）」の「起きる条件」「順序」「見え方」・全体の流れ、
//       設計判断/アビリティ実行.md D-227(技を選んだ時点で予約・攻撃の演出が終わった後に1人ずつ再生)・D-229(誘発トラップの後・HPストッパーの通知と追加ターンの前)・
//       D-231(反撃は反撃を呼ばない・トラップのダメージでは起きない)・D-232(再生する時点で、反撃する側と攻撃者の両方が生きているときだけ)
// 仮定は CounterBattleFixture の冒頭コメントを参照。BattleLoop のコンストラクタは変更なしと仮定する。
// EditModeではUniTask.Yield(手番の終わりの次の周回)が進まないため、次の手番以降は検証しない。
// 今回の範囲外(別チケットのブランチを統合してから扱う): 反撃の前の誘発トラップ(ticket-324)、反撃の後の追加ターン(ticket-315)、
//       反撃で攻撃者が倒れたとき追加ターンを得ないこと(同)、使用回数(ticket-334)
// 全員の攻撃力25・守備力0から始める。敵の技は威力10の1ヒット(=攻撃の1発は35)、反撃は威力0なので攻撃者の守備0に対して25
public class BattleLoop_Counter_Test
{
    const int Hp = 1000;
    const float AllAttack = 25f;
    const int CounterDamage = 25;

    CounterAssets _assets;
    List<UnityEngine.Object> _created;
    List<IDisposable> _subscriptions;

    [SetUp]
    public void SetUp()
    {
        _assets = new CounterAssets();
        _created = new List<UnityEngine.Object>();
        _subscriptions = new List<IDisposable>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
        _assets.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }

    // ---- 敵の手番: 味方が攻撃を受ける ----

    // 敵の技のモーションの最中(ヒットを反映した後も、終了するまで)は、反撃の要求を出さない
    [Test]
    public async Task RunAsync_敵の技のモーションが終わるまで反撃の要求は出ない()
    {
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single);
        GiveStance(battle, battle.Players[0]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "前提: 最初は敵の技の要求だけのはず");
        battle.State.NotifyHit();

        Assert.AreEqual(1, requests.Count);

        await CancelAndAwait(runTask, cts);
    }

    // 敵の技のモーションが終わると、構えを持つ味方の反撃の要求が出る(行為者は味方・名前は反撃・ステートはKaitenGiri・狙う相手は攻撃した敵)
    [Test]
    public async Task RunAsync_技のモーション後に構えを持つ味方の反撃が要求される()
    {
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single);
        GiveStance(battle, battle.Players[0]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State);

        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(battle.Players[0].Id, requests[1].ActorId);
        Assert.AreEqual("反撃", requests[1].AbilityName);
        Assert.AreEqual("KaitenGiri", requests[1].MotionStateName);
        Assert.AreSame(battle.Enemies[0], requests[1].FocusTarget);

        await CancelAndAwait(runTask, cts);
    }

    // 構えを持たない味方が攻撃を受けても、反撃の要求は出ない
    [Test]
    public async Task RunAsync_構えを持たない味方なら反撃は要求されない()
    {
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State);

        Assert.AreEqual(1, requests.Count);

        await CancelAndAwait(runTask, cts);
    }

    // 反撃のヒット(NotifyHit)の時点で、攻撃した敵のHPに反撃のダメージが反映される
    [Test]
    public async Task RunAsync_反撃のダメージはヒットの時点で攻撃者のHPに反映される()
    {
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single);
        GiveStance(battle, battle.Players[0]);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State);
        Assert.AreEqual(Hp, battle.Enemies[0].CurrentHp.CurrentValue, "前提: 反撃のヒット前は攻撃者のHPが減っていないはず");

        battle.State.NotifyHit();

        Assert.AreEqual(Hp - CounterDamage, battle.Enemies[0].CurrentHp.CurrentValue);

        battle.State.NotifyMotionFinished();
        await CancelAndAwait(runTask, cts);
    }

    // 反撃の演出が終わるまで手番は終わらない(ターン順が更新されない)。終わると手番の終わりへ進む
    [Test]
    public async Task RunAsync_反撃の演出が終わったら手番の終わりへ進む()
    {
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single);
        GiveStance(battle, battle.Players[0]);
        var beforeAdvance = battle.TurnManager.UpcomingTurns.CurrentValue;

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State);
        battle.State.NotifyHit();
        Assert.AreSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "反撃の演出が終わるまで手番は終わらないはず");

        battle.State.NotifyMotionFinished();

        Assert.AreNotSame(beforeAdvance, battle.TurnManager.UpcomingTurns.CurrentValue, "反撃の演出が終わったら手番の終わり(EndTurn)へ進むはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // 反撃は手番の中の出来事で、持ち主の構えの持続ターンは減らない(5のまま)
    [Test]
    public async Task RunAsync_反撃しても持ち主の構えの持続ターンは減らない()
    {
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single);
        GiveStance(battle, battle.Players[0]);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State);
        PlayMotion(battle.State);

        Assert.AreEqual(5, battle.Manager.GetActiveEffects(battle.Players[0].Id).Single().RemainingTurns);

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 反撃に反撃しない ----

    // 攻撃者の敵も構えを持っていても、反撃のダメージには反撃しない(反撃の演出が終わっても新たな要求は出ない)
    [Test]
    public async Task RunAsync_反撃のダメージには反撃しない()
    {
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single);
        GiveStance(battle, battle.Players[0]);
        GiveStance(battle, battle.Enemies[0]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State); // 敵の技
        PlayMotion(battle.State); // 味方の反撃

        Assert.AreEqual(2, requests.Count, "反撃のダメージで敵の反撃が要求されてはいけない");

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 複数の反撃持ち ----

    // 全体攻撃で複数の味方が構えを持つとき、対象の並び順に反撃の要求が出る
    [Test]
    public async Task RunAsync_複数の持ち主は対象の並び順に反撃する()
    {
        var battle = CreateEnemyTurn(playerCount: 3, enemyTarget: AbilityTarget.All);
        GiveStance(battle, battle.Players[0]);
        GiveStance(battle, battle.Players[2]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State); // 敵の技
        PlayMotion(battle.State); // 1人目の反撃
        PlayMotion(battle.State); // 2人目の反撃

        CollectionAssert.AreEqual(
            new[] { battle.Enemies[0].Id, battle.Players[0].Id, battle.Players[2].Id },
            requests.Select(r => r.ActorId).ToArray());

        await CancelAllowingCompletion(runTask, cts);
    }

    // 複数の持ち主の反撃は1人ずつ: 1人目の演出が終わるまで、2人目の反撃は要求されない(AbilityMotionStateは1度に1つの要求が前提)
    [Test]
    public async Task RunAsync_複数の反撃は前の演出が終わるまで次を要求しない()
    {
        var battle = CreateEnemyTurn(playerCount: 3, enemyTarget: AbilityTarget.All);
        GiveStance(battle, battle.Players[0]);
        GiveStance(battle, battle.Players[2]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State); // 敵の技
        battle.State.NotifyHit(); // 1人目の反撃のヒット(終了はまだ)

        Assert.AreEqual(2, requests.Count);

        await CancelAndAwait(runTask, cts);
    }

    // 全体攻撃で構えを持たない味方は反撃しない(構えを持つ味方だけが要求に出る)
    [Test]
    public async Task RunAsync_全体攻撃でも構えを持たない味方は反撃しない()
    {
        var battle = CreateEnemyTurn(playerCount: 3, enemyTarget: AbilityTarget.All);
        GiveStance(battle, battle.Players[1]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State);
        PlayMotion(battle.State);

        CollectionAssert.AreEqual(new[] { battle.Enemies[0].Id, battle.Players[1].Id }, requests.Select(r => r.ActorId).ToArray());

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 生死 ----

    // 先の反撃で攻撃者が倒れたら、残りの持ち主の反撃は見送る
    [Test]
    public async Task RunAsync_先の反撃で攻撃者が倒れたら残りの反撃は見送る()
    {
        var battle = CreateEnemyTurn(playerCount: 3, enemyTarget: AbilityTarget.All);
        GiveStance(battle, battle.Players[0]);
        GiveStance(battle, battle.Players[2]);
        battle.Enemies[0].SetCurrentHp(CounterDamage - 5); // 1回目の反撃で倒れる(敵の技は自分のHPに触れない)
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State); // 敵の技
        PlayMotion(battle.State); // 1人目の反撃(敵が倒れる)

        Assert.IsFalse(battle.Enemies[0].IsAlive, "前提: 1人目の反撃で攻撃者が倒れているはず");
        Assert.AreEqual(2, requests.Count, "攻撃者が倒れたので2人目の反撃は見送るはず");

        await CancelAllowingCompletion(runTask, cts);
    }

    // 技を受けて倒れた味方は反撃しない(構えを持っていても見送る)。生きている持ち主だけが反撃する
    [Test]
    public async Task RunAsync_技で倒れた持ち主は反撃せず生きている持ち主だけが反撃する()
    {
        var battle = CreateEnemyTurn(playerCount: 3, enemyTarget: AbilityTarget.All);
        GiveStance(battle, battle.Players[0]);
        GiveStance(battle, battle.Players[2]);
        battle.Players[0].SetCurrentHp(5); // 敵の技(威力10の1発は30を超える)で倒れる
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State); // 敵の技

        Assert.IsFalse(battle.Players[0].IsAlive, "前提: 1人目は技で倒れているはず");
        CollectionAssert.AreEqual(new[] { battle.Enemies[0].Id, battle.Players[2].Id }, requests.Select(r => r.ActorId).ToArray());

        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- 技を選んだ時点で決まる ----

    // 技の途中の追加効果で構えが外れても、その技への反撃は行う(技のモーション終了後に要求が出る)
    [Test]
    public async Task RunAsync_技の途中で構えが外れても反撃する()
    {
        var removing = _assets.Track(ScriptableObject.CreateInstance<StanceRemovingAbilityDataAsset>());
        removing.Name = "構えを剥がす技";
        removing.Power = 10f;
        removing.AttackCount = 1;
        removing.Target = AbilityTarget.Single;
        var battle = CreateEnemyTurn(playerCount: 1, enemyTarget: AbilityTarget.Single, enemyAbility: removing);
        removing.StanceToRemove = GiveStance(battle, battle.Players[0]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        PlayMotion(battle.State); // モーション終了で追加効果が発動し、構えが外れる

        Assert.IsNull(battle.Manager.FindCounterAbility(battle.Players[0].Id), "前提: 構えが外れているはず");
        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(battle.Players[0].Id, requests[1].ActorId);

        await CancelAndAwait(runTask, cts);
    }

    // ---- 味方の手番: 敵が構えを持つ ----

    // 味方の攻撃を受けた敵が構えを持っていれば、モーション終了後に敵が味方へ反撃する(要求の行為者は敵、狙う相手は攻撃した味方)
    [Test]
    public async Task RunAsync_敵が構えを持つ場合は味方の攻撃へ敵が反撃する()
    {
        var battle = CreatePlayerTurn();
        GiveStance(battle, battle.Enemies[0]);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        battle.Menu.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        PlayMotion(battle.State);

        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(battle.Enemies[0].Id, requests[1].ActorId);
        Assert.AreEqual("反撃", requests[1].AbilityName);
        Assert.AreSame(battle.Players[0], requests[1].FocusTarget);

        await CancelAndAwait(runTask, cts);
    }

    // 敵の反撃のダメージが、攻撃した味方のHPに反映される
    [Test]
    public async Task RunAsync_敵の反撃のダメージは攻撃した味方のHPに反映される()
    {
        var battle = CreatePlayerTurn();
        GiveStance(battle, battle.Enemies[0]);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        battle.Menu.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
        PlayMotion(battle.State);

        battle.State.NotifyHit();

        Assert.AreEqual(Hp - CounterDamage, battle.Players[0].CurrentHp.CurrentValue);

        battle.State.NotifyMotionFinished();
        await CancelAllowingCompletion(runTask, cts);
    }

    // ---- トラップでは反撃しない ----

    // 構えを持つ味方が手番の最初のトラップで攻撃を受けても、トラップを付けた敵へ反撃しない(トラップの演出が終わっても反撃の要求は出ず、行動の選択が始まる)
    [Test]
    public async Task RunAsync_トラップのダメージでは反撃しない()
    {
        var battle = CreatePlayerTurn();
        var mage = battle.Enemies[0]; // トラップを付けた敵
        var knight = battle.Players[0];
        GiveStance(battle, knight);
        battle.Manager.TryApply(knight.Id, CreateTrap(), mage);
        var requests = Capture(battle);

        using var cts = new CancellationTokenSource();
        var runTask = battle.Loop.RunAsync(cts.Token);
        Assert.AreEqual(1, requests.Count, "前提: 最初の要求はトラップだけのはず");
        PlayMotion(battle.State); // トラップの演出

        Assert.AreEqual(1, requests.Count, "トラップのダメージでは反撃の要求は出ないはず");
        Assert.AreEqual(1, battle.Menu.AbilitySelectElements.CurrentValue.Count, "トラップの演出が終わったら通常どおり行動の選択が始まるはず");

        await CancelAndAwait(runTask, cts);
    }

    // ---- 部品 ----

    class LoopBattle
    {
        public BattleLoop Loop;
        public BattleMenuManager Menu;
        public TurnManager TurnManager;
        public StatusEffectManager Manager;
        public AbilityMotionState State;
        public List<CharacterStatus> Players;
        public List<CharacterStatus> Enemies;
    }

    // 確実に先手を取る敵1体(威力10・1ヒットの技を1つ持つ)と、遅い味方playerCount人。全員HP1000・攻撃力25・守備力0。
    // 使用者・対象・付与者になるキャラは、BattleSetupData → BattleMemberManager が作った本物で、生きていてIdがあることを確かめる
    LoopBattle CreateEnemyTurn(int playerCount, AbilityTarget enemyTarget, AbilityDataAsset enemyAbility = null)
    {
        var ability = enemyAbility ?? CreateAttackAbility("敵の攻撃");
        ability.Target = enemyTarget;

        var enemyAsset = CreateEnemyAsset("Enemy", speed: 100f);
        enemyAsset.Abilities = new List<AbilityDataAsset> { ability };
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < playerCount; i++)
        {
            var playerAsset = CreatePlayerAsset($"Player{i}", speed: 1f + i);
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        return CreateLoop(playerPairs, new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });
    }

    // 確実に先手を取る味方1人(威力10・1ヒットの単体攻撃を持つ)と、遅い敵1体
    LoopBattle CreatePlayerTurn()
    {
        var playerAsset = CreatePlayerAsset("Player0", speed: 100f);
        playerAsset.Abilities = new List<AbilityDataAsset> { CreateAttackAbility("味方の攻撃", AbilityTarget.Single) };
        var enemyAsset = CreateEnemyAsset("Enemy", speed: 1f);

        return CreateLoop(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });
    }

    LoopBattle CreateLoop(List<PlayerDataPositionPair> playerPairs, List<EnemyDataPositionPair> enemyPairs)
    {
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var menu = new BattleMenuManager();
        var state = new AbilityMotionState();
        var loop = new BattleLoop(
            turnManager, battleMemberManager, menu, statusEffectManager, new SpecialParameterManager(), new TurnOrderCalculator(), CreateFinishedIntroState(), state,
            new HpStopperManager(battleMemberManager, state), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

        var characters = battleMemberManager.Characters;
        foreach (var character in characters)
        {
            character.SetCurrentHp(Hp);
            character.Attack = AllAttack;
            character.Defense = 0f;
            character.AttributeResistance = new List<AttributeTypeResistanceEntry>();
            character.AttackTypeResistance = new List<AttackTypeResistanceEntry>();
        }

        var battle = new LoopBattle
        {
            Loop = loop,
            Menu = menu,
            TurnManager = turnManager,
            Manager = statusEffectManager,
            State = state,
            Players = characters.Where(c => c.Team == CharacterTeam.Player).ToList(),
            Enemies = characters.Where(c => c.Team == CharacterTeam.Enemy).ToList(),
        };
        // 使用者・対象・付与者として使うキャラは、実在して生きている(Idがあり、一覧にいる)ことを確かめる
        foreach (var character in characters)
        {
            Assert.IsFalse(string.IsNullOrEmpty(character.Id), $"前提: {character.Name} のIdが空");
            Assert.IsTrue(character.IsAlive, $"前提: {character.Name} が生きていない");
        }
        Assert.AreEqual(characters.Count, characters.Select(c => c.Id).Distinct().Count(), "前提: キャラのIdが重複している");
        return battle;
    }

    // 反撃の構えをownerに付け(付けたキャラ=本人)、付けた構えを返す
    CounterStanceBuffDataAsset GiveStance(LoopBattle battle, CharacterStatus owner)
    {
        Assert.IsTrue(battle.Players.Concat(battle.Enemies).Contains(owner), "前提: 持ち主が対戦に居ない");
        Assert.IsTrue(owner.IsAlive, "前提: 持ち主が生きていない");
        var stance = _assets.CreateCounterStance(_assets.CreateCounterAbility());
        Assert.IsTrue(battle.Manager.TryApply(owner.Id, stance, owner), "前提: 反撃の構えが付かなかった");
        return stance;
    }

    AbilityDataAsset CreateAttackAbility(string name, AbilityTarget target = AbilityTarget.Single)
    {
        var ability = _assets.Track(ScriptableObject.CreateInstance<AbilityDataAsset>());
        ability.Name = name;
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = target;
        return ability;
    }

    PlayerDataAsset CreatePlayerAsset(string name, float speed)
    {
        var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        asset.Name = name;
        asset.Speed = speed;
        asset.HP = Hp;
        EnsureId(asset);
        _created.Add(asset);
        return asset;
    }

    EnemyDataAsset CreateEnemyAsset(string name, float speed)
    {
        var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        asset.Name = name;
        asset.Speed = speed;
        asset.HP = Hp;
        EnsureId(asset);
        _created.Add(asset);
        return asset;
    }

    // 単体(本人だけに当たる)・攻撃回数1のトラップ
    TrapDebuffDataAsset CreateTrap()
    {
        var baseAbility = _assets.Track(ScriptableObject.CreateInstance<AbilityDataAsset>());
        baseAbility.Name = "1-サンダークレイモア";
        baseAbility.Power = 10f;
        baseAbility.AttackCount = 1;
        baseAbility.Attribute = AttributeType.Thunder;
        baseAbility.AttackType = AttackType.Magic;
        baseAbility.Target = AbilityTarget.Single;

        var trap = _assets.Track(ScriptableObject.CreateInstance<TrapDebuffDataAsset>());
        trap.Name = "（トラップ）サンダークレイモア";
        trap.DurationTurns = 3;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.Scope = TrapScope.Self;
        return trap;
    }

    // モーション要求を記録する(購読は戦闘の間ずっと有効にする)
    List<AbilityMotionRequest> Capture(LoopBattle battle)
    {
        var requests = new List<AbilityMotionRequest>();
        var subscription = battle.State.OnMotionRequested.Subscribe(requests.Add);
        _subscriptions.Add(subscription);
        return requests;
    }

    // 1ヒットのモーションを最後まで進める(ヒットの反映→終了)
    static void PlayMotion(AbilityMotionState state)
    {
        state.NotifyHit();
        state.NotifyMotionFinished();
    }

    // キャンセルトークンを発火させ、RunAsyncがOperationCanceledExceptionで中断することを確認してから返す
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

    // 勝敗が決まって正常終了していてもよい場面(検証はキャンセル前に済ませている)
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

    static BattleIntroState CreateFinishedIntroState()
    {
        var introState = new BattleIntroState();
        introState.NotifyFinished();
        return introState;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // 追加効果で対象の構えを外すテスト用アビリティ
    class StanceRemovingAbilityDataAsset : AbilityDataAsset
    {
        public StatusEffectDataAsset StanceToRemove;

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            foreach (var targetId in targetIds)
            {
                statusEffectManager.TryRemoveEffect(targetId, StanceToRemove);
            }
        }
    }
}
