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

// BattleLoopがアビリティの使用条件(RequiredBuffs)に従うことを検証する(D-145)。
// プレイヤー手番: 行動者のバフ状態を反映したcontextでStartSelectionする。
// 敵手番: 使えるアビリティのうち先頭を使い、使えるものが無ければ何もしない。
public class BattleLoop_AbilityUsability_Test
{
    // プレイヤー手番で、行動者が必要なバフをまとっていなければ、その選択肢は使えない(IsUsable=false)状態でメニューが開く
    [Test]
    public async Task RunAsync_プレイヤー手番で必要なバフをまとっていない選択肢は使えない状態で開く()
    {
        var setup = CreateForPlayerTurn(requiresBuff: true);
        try
        {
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

    // プレイヤー手番で、行動者が必要なバフをまとっていれば(StatusEffectManagerに付与済み)、その選択肢は使える状態でメニューが開く
    [Test]
    public async Task RunAsync_プレイヤー手番で必要なバフをまとっている選択肢は使える状態で開く()
    {
        var setup = CreateForPlayerTurn(requiresBuff: true);
        try
        {
            setup.StatusEffectManager.TryApply(setup.Player.Id, setup.Buff);
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            var elements = setup.BattleMenuManager.AbilitySelectElements.CurrentValue;
            Assert.AreEqual(1, elements.Count, "事前条件としてメニューが開いていないとこのテストの意味がないため");
            Assert.IsTrue(elements[0].IsUsable);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // プレイヤー手番で、判定に使われるのは行動者自身のバフであり、敵が必要なバフをまとっていても使えない状態で開く
    [Test]
    public async Task RunAsync_プレイヤー手番で敵だけが必要なバフをまとっていても使えない状態で開く()
    {
        var setup = CreateForPlayerTurn(requiresBuff: true);
        try
        {
            setup.StatusEffectManager.TryApply(setup.Enemy.Id, setup.Buff);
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

    // 敵手番で、先頭のアビリティが使えない(必要なバフが無い)とき、使える2番目のアビリティが使われる
    [Test]
    public async Task RunAsync_敵手番で先頭が使えないと使える2番目のアビリティを使う()
    {
        var setup = CreateForEnemyTurn(
            ("Unusable", requiresBuff: true),
            ("UsableFirst", requiresBuff: false));
        try
        {
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "UsableFirst" }, requested);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 敵手番で、使えるアビリティが複数あるときは、使えるもののうち先頭が使われる(使えない先頭は飛ばし、後ろの使えるものは使わない)
    [Test]
    public async Task RunAsync_敵手番で使えるアビリティが複数あると使えるもののうち先頭を使う()
    {
        var setup = CreateForEnemyTurn(
            ("Unusable", requiresBuff: true),
            ("UsableFirst", requiresBuff: false),
            ("UsableSecond", requiresBuff: false));
        try
        {
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "UsableFirst" }, requested);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 敵手番で、敵が必要なバフをまとっていれば、条件付きの先頭アビリティがそのまま使われる
    [Test]
    public async Task RunAsync_敵手番で必要なバフをまとっていると条件付きの先頭アビリティを使う()
    {
        var setup = CreateForEnemyTurn(
            ("Conditional", requiresBuff: true),
            ("Plain", requiresBuff: false));
        try
        {
            setup.StatusEffectManager.TryApply(setup.Enemy.Id, setup.Buff);
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "Conditional" }, requested);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 敵手番で、判定に使われるのは敵自身のバフであり、プレイヤー側だけが必要なバフをまとっていても条件付きアビリティは使われない
    [Test]
    public async Task RunAsync_敵手番で相手だけが必要なバフをまとっていても条件付きアビリティは使わない()
    {
        var setup = CreateForEnemyTurn(
            ("Conditional", requiresBuff: true),
            ("Plain", requiresBuff: false));
        try
        {
            setup.StatusEffectManager.TryApply(setup.Players[0].Id, setup.Buff);
            var requested = new List<string>();
            using var subscription = setup.AbilityMotionState.OnMotionRequested.Subscribe(r => requested.Add(r.AbilityName));
            using var cts = new CancellationTokenSource();
            var runTask = setup.BattleLoop.RunAsync(cts.Token);

            CollectionAssert.AreEqual(new[] { "Plain" }, requested);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            setup.Cleanup();
        }
    }

    // 敵手番で、使えるアビリティが1つも無ければモーションを要求しない(何もしない)
    [Test]
    public async Task RunAsync_敵手番で使えるアビリティが無いとモーションを要求しない()
    {
        var setup = CreateForEnemyTurn(("Unusable", requiresBuff: true));
        try
        {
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

    // OnValidateはCreateInstanceでは自動実行されずIdが空のままになるため、明示的に採番する
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // Idが全部空だと「どのバフでもHasBuffが一致する」状態になりテストが無意味になるため、明示的に採番する
    static BuffDataAsset CreateBuff(List<UnityEngine.Object> created)
    {
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = "青龍の加護";
        buff.Frame = EffectFrame.Silver;
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(buff, null);
        created.Add(buff);
        return buff;
    }

    static AbilityDataAsset CreateAbility(List<UnityEngine.Object> created, string name, BuffDataAsset requiredBuff)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = name;
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        ability.RequiredBuffs = requiredBuff == null ? new BuffDataAsset[0] : new[] { requiredBuff };
        created.Add(ability);
        return ability;
    }

    class Setup
    {
        public BattleLoop BattleLoop;
        public BattleMenuManager BattleMenuManager;
        public StatusEffectManager StatusEffectManager;
        public AbilityMotionState AbilityMotionState;
        public BuffDataAsset Buff;
        public CharacterStatus Player;
        public List<CharacterStatus> Players;
        public CharacterStatus Enemy;
        public Action Cleanup;
    }

    // プレイヤー手番検証用: 確実に先手を取る速いプレイヤー1人(requiresBuffならBuffが必要なアビリティを1つ持つ)と遅い敵1体を用意する
    static Setup CreateForPlayerTurn(bool requiresBuff)
    {
        var created = new List<UnityEngine.Object>();
        var buff = CreateBuff(created);

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 100f; // 敵より確実に速く、必ず先手になるようにする
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        created.Add(playerAsset);
        playerAsset.Abilities = new List<AbilityDataAsset> { CreateAbility(created, "PlayerAbility", requiresBuff ? buff : null) };

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var setup = Build(battleSetupData, created);
        setup.Buff = buff;
        setup.Player = setup.Players[0];
        return setup;
    }

    // 敵手番検証用: 指定したアビリティ群(requiresBuffならBuffが必要)を持つ確実に先手を取る速い敵1体と、遅いプレイヤー2人を用意する
    static Setup CreateForEnemyTurn(params (string name, bool requiresBuff)[] abilities)
    {
        var created = new List<UnityEngine.Object>();
        var buff = CreateBuff(created);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 100f; // プレイヤーより確実に速く、必ず先手になるようにする
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);
        enemyAsset.Abilities = abilities
            .Select(a => CreateAbility(created, a.name, a.requiresBuff ? buff : null))
            .ToList();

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

        var setup = Build(battleSetupData, created);
        setup.Buff = buff;
        return setup;
    }

    static Setup Build(BattleSetupData battleSetupData, List<UnityEngine.Object> created)
    {
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var specialParameterManager = new SpecialParameterManager();
        var battleMenuManager = new BattleMenuManager();
        var abilityMotionState = new AbilityMotionState();
        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, battleMenuManager, statusEffectManager, specialParameterManager, new TurnOrderCalculator(), CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState());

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
            Players = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Player).ToList(),
            Enemy = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy),
            Cleanup = Cleanup,
        };
    }
}
