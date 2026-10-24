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

// BattleLoopが、戦闘ごとに1つのAbilityUseManagerをメニュー・AbilityExecutor・敵AIへ渡して、
// アビリティの使用回数を数えることの検証。
// 根拠: Spec-Documents ticket/330 システム/アビリティ実行.md「使用回数」・登場クラス(BattleLoop)、
//   設計判断/アビリティ実行.md D-204〜D-206・D-209・D-210
//   - BattleLoopは AbilityUseManager を受け取り、AbilityContext(メニュー・敵AIの判定)と AbilityExecutor.Execute に渡す
//   - プレイヤー手番: メニューは残り回数入りで開き、0回の選択肢は使えない。回数が減るのは実際に使った瞬間(確定してExecuteが走ったとき)
//   - 敵手番: 敵も同じ仕組みで数え、使い切ったアビリティは選ばない
//   - 大地の魔力: 付いていれば回数を減らさず1.05倍になり解除される。0回のアビリティは大地の魔力があっても使えない
// 仮定した点は AbilityUseTestFixture の冒頭コメントに加えて、BattleLoopのコンストラクタが AbilityUseManager を
// abilityUseManager という名前の引数で受け取ること(本番はVContainerから注入されるため、既存テストが省略できるかは実装に委ねる)。
// 使用者・対象は実在する生存キャラ(Build内で確認する)。
public class BattleLoop_UseCount_Test
{
    // ---- プレイヤー手番: メニュー ----

    // 回数制限ありのアビリティは、残り=最大の選択肢としてメニューが開く
    [Test]
    public async Task RunAsync_プレイヤー手番のメニューは残り回数入りで開く()
    {
        var limited = new AbilitySpec("サンダークレイモア", maxUses: 3);
        var unlimited = new AbilitySpec("メテオ", maxUses: 0);
        var setup = CreateForPlayerTurn(limited, unlimited);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            var elements = setup.BattleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(2, elements.Count, "事前条件としてメニューが開いていないとこのテストの意味がないため");
            Assert.AreEqual(3, elements[0].RemainingUses);
            Assert.AreEqual(3, elements[0].MaxUses);
            Assert.IsNull(elements[1].RemainingUses);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 使い切ったアビリティは、一覧に残ったまま使えない(IsUsable=false)選択肢としてメニューが開く
    [Test]
    public async Task RunAsync_使い切ったアビリティは使えない状態でメニューが開く()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("サンダークレイモア", maxUses: 2));
        try
        {
            setup.Exhaust(setup.Player, setup.PlayerAbilities[0]);
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            var elements = setup.BattleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(1, elements.Count, "事前条件としてメニューが開いていないとこのテストの意味がないため");
            Assert.IsFalse(elements[0].IsUsable);
            Assert.AreEqual(0, elements[0].RemainingUses);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 大地の魔力が付いていても、使い切ったアビリティは使えない状態でメニューが開く(D-210)
    [Test]
    public async Task RunAsync_大地の魔力が付いていても使い切ったアビリティは使えない()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("サンダークレイモア", maxUses: 2));
        try
        {
            setup.Exhaust(setup.Player, setup.PlayerAbilities[0]);
            setup.StatusEffectManager.TryApply(setup.Player.Id, setup.CreateEarthPower(), setup.Player);
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            var elements = setup.BattleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(1, elements.Count, "事前条件としてメニューが開いていないとこのテストの意味がないため");
            Assert.IsFalse(elements[0].IsUsable);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // ---- プレイヤー手番: 回数が減るタイミング ----

    // メニューが開いただけ・カーソルを動かしただけの間は、残りは減らない
    [Test]
    public async Task RunAsync_メニューを開いただけでは残りは減らない()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("サンダークレイモア", maxUses: 3));
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);
            Assert.AreEqual(1, setup.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件としてメニューが開いていること");

            Assert.AreEqual(3, setup.Remaining(setup.Player, setup.PlayerAbilities[0]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // アビリティを確定して実行されると、残りが1減る
    [Test]
    public async Task RunAsync_確定して使うと残りが1減る()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("サンダークレイモア", maxUses: 3));
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            setup.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            setup.AbilityMotionState.NotifyHit();

            Assert.AreEqual(2, setup.Remaining(setup.Player, setup.PlayerAbilities[0]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 無制限のアビリティを確定して使っても、使えない状態にはならない(残りを持たないまま)
    [Test]
    public async Task RunAsync_無制限のアビリティを使っても残り回数を持たない()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("メテオ", maxUses: 0));
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            setup.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            setup.AbilityMotionState.NotifyHit();

            Assert.IsTrue(setup.IsUsable(setup.Player, setup.PlayerAbilities[0]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // SingleAllyで味方選択に進んだ後、キャンセルして戻っても残りは減らない。選び直して確定したときに1だけ減る(二重に減らない)
    [Test]
    public async Task RunAsync_味方選択をキャンセルして戻れば減らず選び直した確定で1だけ減る()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("癒し", maxUses: 3, target: AbilityTarget.SingleAlly));
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);
            var ability = setup.PlayerAbilities[0];

            setup.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            Assert.IsTrue(setup.BattleMenuManager.IsSelectingAlly.CurrentValue, "事前条件として味方選択に進んでいること");
            setup.BattleMenuManager.CancelAllySelect();
            Assert.AreEqual(3, setup.Remaining(setup.Player, ability), "キャンセルして戻れば減らない");

            setup.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            setup.BattleMenuManager.ConfirmAlly(0);
            setup.AbilityMotionState.NotifyHit();

            Assert.AreEqual(2, setup.Remaining(setup.Player, ability), "選び直して使った1回ぶんだけ減る");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // ---- 大地の魔力 ----

    // 大地の魔力が付いた状態で使うと、残りは減らず、大地の魔力は解除され、敵へのダメージが1.05倍(Power20 → 21)になる
    [Test]
    public async Task RunAsync_大地の魔力が付いていると回数を減らさず解除され1_05倍で当たる()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("サンダークレイモア", maxUses: 3, power: 20f));
        try
        {
            var earth = setup.CreateEarthPower();
            setup.StatusEffectManager.TryApply(setup.Player.Id, earth, setup.Player);
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            setup.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            setup.AbilityMotionState.NotifyHit();

            Assert.AreEqual(3, setup.Remaining(setup.Player, setup.PlayerAbilities[0]), "残り回数を減らさない");
            Assert.IsFalse(setup.StatusEffectManager.GetActiveEffects(setup.Player.Id).Any(e => e.Asset == earth), "大地の魔力は解除される");
            Assert.AreEqual(100 - 21, setup.Enemy.CurrentHp.CurrentValue, "ダメージは20ではなく1.05倍の21");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // ---- 敵手番 ----

    // 敵が回数制限ありのアビリティを使うと、プレイヤーと同じ仕組みで残りが減る(1回制限なら0になる)
    [Test]
    public async Task RunAsync_敵手番でも使ったアビリティの残りが減る()
    {
        var setup = CreateForEnemyTurn(new AbilitySpec("ブレス", maxUses: 1));
        try
        {
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "ブレス" }, requested, "事前条件として敵がアビリティを使っていること");
            Assert.AreEqual(0, setup.Remaining(setup.Enemy, setup.EnemyAbilities[0]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 敵の先頭のアビリティが使い切られていると、敵は使える2番目のアビリティを使う
    [Test]
    public async Task RunAsync_敵手番で使い切ったアビリティは選ばれず次のアビリティが使われる()
    {
        var setup = CreateForEnemyTurn(new AbilitySpec("ブレス", maxUses: 1), new AbilitySpec("かみつく", maxUses: 0));
        try
        {
            setup.Exhaust(setup.Enemy, setup.EnemyAbilities[0]);
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "かみつく" }, requested);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 敵のアビリティがすべて使い切られていると、敵は何も使わない(モーションを要求しない)
    [Test]
    public async Task RunAsync_敵手番で全部使い切っていると何もしない()
    {
        var setup = CreateForEnemyTurn(new AbilitySpec("ブレス", maxUses: 1));
        try
        {
            setup.Exhaust(setup.Enemy, setup.EnemyAbilities[0]);
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.IsEmpty(requested);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // ---- helpers ----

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

    static BattleIntroState CreateFinishedIntroState()
    {
        var introState = new BattleIntroState();
        introState.NotifyFinished();
        return introState;
    }

    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    readonly struct AbilitySpec
    {
        public AbilitySpec(string name, int maxUses, float power = 10f, AbilityTarget target = AbilityTarget.Single)
        {
            Name = name;
            MaxUses = maxUses;
            Power = power;
            Target = target;
        }

        public string Name { get; }
        public int MaxUses { get; }
        public float Power { get; }
        public AbilityTarget Target { get; }
    }

    class Setup
    {
        public BattleLoop BattleLoop;
        public BattleMenuManager BattleMenuManager;
        public StatusEffectManager StatusEffectManager;
        public SpecialParameterManager SpecialParameterManager;
        public TurnOrderCalculator TurnOrderCalculator;
        public AbilityMotionState AbilityMotionState;
        public AbilityUseManager UseManager;
        public IReadOnlyList<CharacterStatus> Characters;
        public CharacterStatus Player;
        public CharacterStatus Enemy;
        public List<AbilityDataAsset> PlayerAbilities;
        public List<AbilityDataAsset> EnemyAbilities;
        public List<UnityEngine.Object> Created;
        public Action Cleanup;

        public AbilityContext Context(CharacterStatus user) =>
            new AbilityContext(user, Characters, StatusEffectManager, SpecialParameterManager, abilityUseManager: UseManager);

        public int? Remaining(CharacterStatus user, AbilityDataAsset ability) => Context(user).GetSelfRemainingUses(ability);

        public bool IsUsable(CharacterStatus user, AbilityDataAsset ability) => ability.IsUsable(Context(user));

        // abilityを最大回数ぶん使って使い切らせる(戦闘の途中で使い切った状態を作る)。モーションはどこにも流さない
        public void Exhaust(CharacterStatus user, AbilityDataAsset ability)
        {
            var target = Characters.First(c => c.Team != user.Team && c.IsAlive);
            for (var i = 0; i < ability.MaxUses; i++)
            {
                AbilityExecutor.Execute(
                    ability, user, Characters, StatusEffectManager, SpecialParameterManager, TurnOrderCalculator, new AbilityMotionState(),
                    selectedTarget: target, abilityUseManager: UseManager);
            }
            Assert.AreEqual(0, Remaining(user, ability), "事前条件として使い切っていること");
        }

        public NextAbilityBuffDataAsset CreateEarthPower()
        {
            var buff = ScriptableObject.CreateInstance<NextAbilityBuffDataAsset>();
            buff.Name = "大地の魔力";
            buff.DurationTurns = 2;
            buff.Frame = EffectFrame.Silver;
            buff.DamageMultiplier = 1.05f;
            buff.SkipUseCost = true;
            AbilityUseTestFixture.EnsureStatusEffectId(buff);
            Created.Add(buff);
            return buff;
        }
    }

    // プレイヤー手番検証用: 確実に先手を取る速いプレイヤー1人(指定のアビリティを持つ。Attack=0)と、遅い敵1体、遅い味方1人を用意する
    static Setup CreateForPlayerTurn(params AbilitySpec[] abilities)
    {
        var created = new List<UnityEngine.Object>();

        var playerAssets = new List<PlayerDataAsset>();
        for (var i = 0; i < 2; i++)
        {
            var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            playerAsset.Name = $"Player{i}";
            playerAsset.Speed = i == 0 ? 100f : 10f; // 先頭が敵より確実に速く、必ず先手になるようにする
            playerAsset.HP = 100;
            playerAsset.Attack = 0f;
            EnsureId(playerAsset);
            created.Add(playerAsset);
            playerAssets.Add(playerAsset);
        }
        var playerAbilities = abilities.Select(a => CreateAbility(created, a)).ToList();
        playerAssets[0].Abilities = playerAbilities;

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);

        var setup = Build(
            playerAssets.Select((a, i) => new PlayerDataPositionPair(a, i)).ToList(),
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) },
            created);
        setup.PlayerAbilities = playerAbilities;
        return setup;
    }

    // 敵手番検証用: 指定のアビリティを持つ確実に先手を取る速い敵1体と、遅いプレイヤー1人を用意する
    static Setup CreateForEnemyTurn(params AbilitySpec[] abilities)
    {
        var created = new List<UnityEngine.Object>();

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 10f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        created.Add(playerAsset);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 100f; // プレイヤーより確実に速く、必ず先手になるようにする
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);
        var enemyAbilities = abilities.Select(a => CreateAbility(created, a)).ToList();
        enemyAsset.Abilities = enemyAbilities;

        var setup = Build(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) },
            created);
        setup.EnemyAbilities = enemyAbilities;
        return setup;
    }

    static AbilityDataAsset CreateAbility(List<UnityEngine.Object> created, AbilitySpec spec)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = spec.Name;
        ability.MaxUses = spec.MaxUses;
        ability.Power = spec.Power;
        ability.AttackCount = 1;
        ability.Target = spec.Target;
        created.Add(ability);
        return ability;
    }

    static Setup Build(List<PlayerDataPositionPair> players, List<EnemyDataPositionPair> enemies, List<UnityEngine.Object> created)
    {
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(players, enemies);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, turnOrderCalculator);
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();
        var battleMenuManager = new BattleMenuManager();
        var abilityMotionState = new AbilityMotionState();
        var useManager = new AbilityUseManager();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, turnOrderCalculator, CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState(),
            abilityUseManager: useManager);

        var characters = battleMemberManager.Characters;
        // 使用者・対象が実在し、生存しているHPであることを確かめる
        foreach (var character in characters)
        {
            Assert.IsNotNull(character);
            Assert.IsTrue(character.IsAlive, $"{character.Name} は生存しているHPであること");
        }
        var player = characters.First(c => c.Team == CharacterTeam.Player);
        var enemy = characters.First(c => c.Team == CharacterTeam.Enemy);

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return new Setup
        {
            BattleLoop = battleLoop,
            BattleMenuManager = battleMenuManager,
            StatusEffectManager = statusEffectManager,
            SpecialParameterManager = specialParameterManager,
            TurnOrderCalculator = turnOrderCalculator,
            AbilityMotionState = abilityMotionState,
            UseManager = useManager,
            Characters = characters,
            Player = player,
            Enemy = enemy,
            Created = created,
            Cleanup = Cleanup,
        };
    }
}
