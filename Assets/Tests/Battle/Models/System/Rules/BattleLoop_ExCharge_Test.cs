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

// BattleLoop が、戦闘ごとに1つの ExChargeManager をメニュー・敵AIの判定(AbilityContext)へ渡し、
// 手番の技を実行した直後に NotifyAbilityUsed(actor, 選んだアビリティ) を呼ぶことの検証。
// 根拠: Spec-Documents main システム/EXチャージ.md「全体の流れ」「登場クラス」(BattleLoop)、設計判断/EXチャージ.md D-262・D-263
//   - プレイヤー手番: メニューはチャージの割合入りで開き、溜まっていないEXは使えない
//   - 手番でEX以外を使うと、そのキャラのEXに行動のぶん(+20)が足される。EXを使うと0に戻る
//   - すり替わるEX(憑依斬)は、選んだ元のアビリティで0に戻す(すり替わり先ではない)
//   - 敵手番でも同じ仕組みで溜まる
// 仮定した点: BattleLoop のコンストラクタは ExChargeManager を exChargeManager という名前の省略可能な引数で受け取る
//   (abilityUseManager と同じ形。本番はVContainerから注入)。その他は ExChargeTestFixture の冒頭コメント参照。
// 使用者・対象は実在する生存キャラ(Build内で確認する)。
public class BattleLoop_ExCharge_Test
{
    // ---- プレイヤー手番: メニュー ----

    // 戦闘開始直後のプレイヤー手番では、EXの選択肢は割合0.5・使えない状態でメニューが開く。EX以外は割合を持たない
    [Test]
    public async Task RunAsync_プレイヤー手番のメニューはチャージの割合入りで開く()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("斬撃", 0), new AbilitySpec("EX-サンダークレイモア", 100));
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            var elements = setup.BattleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(2, elements.Count, "事前条件としてメニューが開いていないとこのテストの意味がないため");
            Assert.IsNull(elements[0].ChargeRatio);
            Assert.AreEqual(0.5f, elements[1].ChargeRatio.Value, 1e-5f);
            Assert.IsFalse(elements[1].IsUsable);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 戦闘の途中で満タンになっていれば、EXは使える状態でメニューが開く
    [Test]
    public async Task RunAsync_満タンのEXは使える状態でメニューが開く()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("斬撃", 0), new AbilitySpec("EX-サンダークレイモア", 100));
        try
        {
            setup.Fill(setup.Player);
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            var elements = setup.BattleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(2, elements.Count, "事前条件としてメニューが開いていないとこのテストの意味がないため");
            Assert.AreEqual(1f, elements[1].ChargeRatio.Value, 1e-5f);
            Assert.IsTrue(elements[1].IsUsable);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // ---- プレイヤー手番: 行動のチャージとリセット ----

    // メニューが開いただけでは、チャージは増えない
    [Test]
    public async Task RunAsync_メニューを開いただけではチャージは増えない()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("斬撃", 0), new AbilitySpec("EX-サンダークレイモア", 100));
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);
            Assert.AreEqual(2, setup.BattleMenuManager.AbilitySelectElements.CurrentValue.Count, "事前条件としてメニューが開いていること");

            Assert.AreEqual(50, setup.Charge(setup.Player, setup.PlayerAbilities[1]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 手番でEX以外を確定して使うと、そのキャラのEXに+20される(50→70)
    [Test]
    public async Task RunAsync_EX以外を使うとEXのチャージが20増える()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("斬撃", 0), new AbilitySpec("EX-サンダークレイモア", 100));
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            setup.BattleMenuManager.Confirm(abilityIndex: 0, enemyTargetIndex: 0);
            setup.AbilityMotionState.NotifyHit();

            Assert.AreEqual(70, setup.Charge(setup.Player, setup.PlayerAbilities[1]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 手番で満タンのEXを確定して使うと、そのEXのチャージは0に戻る
    [Test]
    public async Task RunAsync_EXを使うと0に戻る()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("斬撃", 0), new AbilitySpec("EX-サンダークレイモア", 100));
        try
        {
            setup.Fill(setup.Player);
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            setup.BattleMenuManager.Confirm(abilityIndex: 1, enemyTargetIndex: 0);
            setup.AbilityMotionState.NotifyHit();

            Assert.AreEqual(0, setup.Charge(setup.Player, setup.PlayerAbilities[1]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // すり替わるEX(憑依斬)を確定して使うと、すり替わり先ではなく選んだ元のアビリティのチャージが0に戻る(D-262・D-263)
    [Test]
    public async Task RunAsync_すり替わるEXを使うと元のアビリティのチャージが0に戻る()
    {
        var setup = CreateForPlayerTurn(new AbilitySpec("斬撃", 0));
        try
        {
            var buff = setup.CreateBuff("青龍の加護");
            var variant = CreateAbility(setup.Created, new AbilitySpec("憑依斬(青龍)", 0));
            var hyoizan = ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
            hyoizan.Name = "憑依斬";
            hyoizan.ChargeRequired = 100;
            hyoizan.Target = AbilityTarget.Single;
            hyoizan.Variants.Add(new BuffVariantAbilityDataAsset.Variant { RequiredBuff = buff, Ability = variant });
            setup.Created.Add(hyoizan);
            setup.Player.Abilities.Add(hyoizan);
            Assert.IsTrue(setup.StatusEffectManager.TryApply(setup.Player.Id, buff, setup.Player), "事前条件として加護が付くこと");
            setup.Fill(setup.Player);
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            setup.BattleMenuManager.Confirm(abilityIndex: 1, enemyTargetIndex: 0);
            setup.AbilityMotionState.NotifyHit();

            CollectionAssert.AreEqual(new[] { "憑依斬(青龍)" }, requested, "事前条件としてすり替わり先が実行されていること");
            Assert.AreEqual(0, setup.Charge(setup.Player, hyoizan));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // ---- 敵手番 ----

    // 敵がEX以外を使うと、プレイヤーと同じ仕組みで敵のEXに+20される(敵の溜まっていないEXは選ばれない)
    [Test]
    public async Task RunAsync_敵手番でEX以外を使うと敵のEXのチャージが増える()
    {
        var setup = CreateForEnemyTurn(new AbilitySpec("EX-ブレス", 100), new AbilitySpec("かみつく", 0));
        try
        {
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "かみつく" }, requested, "事前条件として敵が溜まっていないEXではなく使えるアビリティを使っていること");
            Assert.AreEqual(70, setup.Charge(setup.Enemy, setup.EnemyAbilities[0]));

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 敵が満タンのEXを使うと、敵のEXのチャージは0に戻る
    [Test]
    public async Task RunAsync_敵手番でEXを使うと0に戻る()
    {
        var setup = CreateForEnemyTurn(new AbilitySpec("EX-ブレス", 100));
        try
        {
            setup.Fill(setup.Enemy);
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "EX-ブレス" }, requested, "事前条件として敵がEXを使っていること");
            Assert.AreEqual(0, setup.Charge(setup.Enemy, setup.EnemyAbilities[0]));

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
        public AbilitySpec(string name, int chargeRequired, float power = 10f)
        {
            Name = name;
            ChargeRequired = chargeRequired;
            Power = power;
        }

        public string Name { get; }
        public int ChargeRequired { get; }
        public float Power { get; }
    }

    class Setup
    {
        public BattleLoop BattleLoop;
        public BattleMenuManager BattleMenuManager;
        public StatusEffectManager StatusEffectManager;
        public AbilityMotionState AbilityMotionState;
        public ExChargeManager ExChargeManager;
        public CharacterStatus Player;
        public CharacterStatus Enemy;
        public List<AbilityDataAsset> PlayerAbilities;
        public List<AbilityDataAsset> EnemyAbilities;
        public List<UnityEngine.Object> Created;
        public Action Cleanup;

        public int? Charge(CharacterStatus user, AbilityDataAsset ability) => ExChargeManager.GetCharge(user.Id, ability);

        // userのEXを満タン(50+20×3で100)にする。チャージの要らないアビリティを使ったと3回通知する
        public void Fill(CharacterStatus user)
        {
            var filler = CreateAbility(Created, new AbilitySpec("行動用", 0));
            for (var i = 0; i < 3; i++)
            {
                ExChargeManager.NotifyAbilityUsed(user, filler);
            }
        }

        public BuffDataAsset CreateBuff(string name)
        {
            var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
            buff.Name = name;
            buff.DurationTurns = 3;
            buff.Frame = EffectFrame.Silver;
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
        ability.ChargeRequired = spec.ChargeRequired;
        ability.Power = spec.Power;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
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

        // 仕様の数値(行動+20・最大HPの1%につき+1・上限+30・下限5%・開始50%)
        var settings = ScriptableObject.CreateInstance<ExChargeSettingsDataAsset>();
        settings.ActionCharge = 20;
        settings.DamageChargePerHpPercent = 1;
        settings.MaxDamageCharge = 30;
        settings.MinDamageHpPercent = 5;
        settings.InitialChargeRatio = 0.5f;
        created.Add(settings);
        var exChargeManager = new ExChargeManager(settings, abilityMotionState);

        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, turnOrderCalculator, CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState, null, null), new HpStopperReleaseNoticeState(), new TotalDamagePopupState(),
            abilityUseManager: new AbilityUseManager(),
            exChargeManager: exChargeManager);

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
            AbilityMotionState = abilityMotionState,
            ExChargeManager = exChargeManager,
            Player = player,
            Enemy = enemy,
            Created = created,
            Cleanup = Cleanup,
        };
    }
}
