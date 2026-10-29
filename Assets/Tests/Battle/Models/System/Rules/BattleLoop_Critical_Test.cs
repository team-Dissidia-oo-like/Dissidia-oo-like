using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

// 敵の手番で、BattleLoop が受け取った IRandomSource をアビリティ実行のクリティカル判定に渡す(敵も同じ仕組みで判定する)ことの検証。
// 根拠: Spec-Documents(ticket/329、PR #77) システム/アビリティ実行.md「クリティカル」(敵も同じ仕組みで判定する)、
//       設計判断/アビリティ実行.md D-214(BattleLoop が IRandomSource を受け取って Execute へ渡す)・D-220(敵も同じ仕組み)
// 設計書から決めきれず、こう仮定した点:
// - BattleLoop のコンストラクタは、既存の末尾の EnemyAbilitySelector の次に IRandomSource を1つ足した形(省略可能)。
//   設計書は「BattleLoop が IRandomSource を受け取る」としか書いていない。引数の位置が違えば、このファイルの new BattleLoop(...) だけ直す
// - プレイヤーの手番(メニュー選択を経る経路)の Execute への受け渡しは、メニュー操作の準備が大きいので、ここでは検証しない
// 共通の数値: 敵の攻撃力0・威力10 → 通常の1発は10、クリティカルは15(プレイヤーのHP100)
public class BattleLoop_Critical_Test
{
    // 敵がクリティカル率40%のバフを持ち、乱数が通る値(0)を返すなら、プレイヤーは15のダメージを受ける。乱数の判定は Next(100) が1回だけ
    [Test]
    public async Task RunAsync_敵の手番でも渡された乱数でクリティカルが判定される()
    {
        var random = new RoutedRandomSource(critRoll: 0);
        var (battleLoop, player, abilityMotionState, cleanup) = CreateBattleLoopForEnemyTurn(random, enemyCriticalRate: 0.4f);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);
            abilityMotionState.NotifyHit();

            Assert.AreEqual(100 - 15, player.CurrentHp.CurrentValue, "クリティカルで1.5倍(10 → 15)のダメージが入るはず");
            Assert.AreEqual(1, random.CriticalCalls, "クリティカルの判定(Next(100))が1回だけ引かれるはず");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // 乱数が通らない値(99)なら、通常の10のダメージ(乱数は引かれる)
    [Test]
    public async Task RunAsync_敵の手番で乱数が通らなければ通常のダメージ()
    {
        var random = new RoutedRandomSource(critRoll: 99);
        var (battleLoop, player, abilityMotionState, cleanup) = CreateBattleLoopForEnemyTurn(random, enemyCriticalRate: 0.4f);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);
            abilityMotionState.NotifyHit();

            Assert.AreEqual(100 - 10, player.CurrentHp.CurrentValue);
            Assert.AreEqual(1, random.CriticalCalls);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // 敵がクリティカル率を上げる手段を持たない(率0%)なら、クリティカルの乱数は1度も引かれない(敵AIの選択の乱数列を動かさない)
    [Test]
    public async Task RunAsync_敵の率が0パーセントならクリティカルの乱数を引かない()
    {
        var random = new RoutedRandomSource(critRoll: 0);
        var (battleLoop, player, abilityMotionState, cleanup) = CreateBattleLoopForEnemyTurn(random, enemyCriticalRate: null);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);
            abilityMotionState.NotifyHit();

            Assert.AreEqual(100 - 10, player.CurrentHp.CurrentValue);
            Assert.AreEqual(0, random.CriticalCalls);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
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

    // OnValidateはCreateInstanceでは自動実行されずIdが空のままになるため、明示的に採番する
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // 確実に先手を取る速い敵1体(威力10の単体攻撃だけを持つ)と、遅いプレイヤー2人を用意する。
    // 実際のゲームと同じく、BattleSetupData → BattleMemberManager が作った本物のキャラを使う。
    // enemyCriticalRate が null でなければ、敵にそのクリティカル率を上げるバフを付ける
    static (BattleLoop battleLoop, CharacterStatus targetPlayer, AbilityMotionState abilityMotionState, Action cleanup)
        CreateBattleLoopForEnemyTurn(IRandomSource random, float? enemyCriticalRate)
    {
        var created = new List<UnityEngine.Object>();

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = "単体攻撃";
        ability.Power = 10f;
        ability.AttackCount = 1;
        ability.Target = AbilityTarget.Single;
        ability.ActivationConditions = Array.Empty<AbilityActivationConditionDataAsset>();
        created.Add(ability);

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 100f; // プレイヤーより確実に速く、必ず先手になるようにする
        enemyAsset.HP = 100;
        enemyAsset.Abilities = new List<AbilityDataAsset> { ability };
        EnsureId(enemyAsset);
        created.Add(enemyAsset);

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
        battleSetupData.Set(playerPairs, new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });

        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, turnOrderCalculator);
        var statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        var abilityMotionState = new AbilityMotionState();
        var enemy = battleMemberManager.Characters.First(c => c.Name == "Enemy");
        var targetPlayer = battleMemberManager.Characters.First(c => c.Name == "Player0");
        enemy.Attack = 0f;
        Assert.IsTrue(enemy.IsAlive && targetPlayer.IsAlive, "前提: 敵と対象が生きている");
        Assert.IsFalse(string.IsNullOrEmpty(enemy.Id) || string.IsNullOrEmpty(targetPlayer.Id), "前提: Idがある");

        if (enemyCriticalRate.HasValue)
        {
            var buff = ScriptableObject.CreateInstance<CriticalRateBuffDataAsset>();
            buff.Name = "敵の率";
            buff.DurationTurns = 5;
            buff.Frame = EffectFrame.Silver;
            buff.Category = BuffCategory.Other;
            buff.Rate = enemyCriticalRate.Value;
            buff.OnlyWhenTargetHasNoBuffs = false;
            created.Add(buff);
            Assert.IsTrue(statusEffectManager.TryApply(enemy.Id, buff, enemy), "前提: 敵に率のバフが付く");
        }

        var battleLoop = new BattleLoop(
            turnManager, battleMemberManager, new BattleMenuManager(), statusEffectManager, new SpecialParameterManager(), turnOrderCalculator,
            CreateFinishedIntroState(), abilityMotionState,
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState(),
            new EnemyAbilitySelector(random), random);

        void Cleanup()
        {
            foreach (var obj in created)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        return (battleLoop, targetPlayer, abilityMotionState, Cleanup);
    }

    // 敵AIの選択(候補の数が上限)には常に0を返し、クリティカルの判定(上限100)にはテストが決めた値を返す乱数。判定が何回引かれたかを数える
    class RoutedRandomSource : IRandomSource
    {
        readonly int _critRoll;

        public int CriticalCalls { get; private set; }

        public RoutedRandomSource(int critRoll)
        {
            _critRoll = critRoll;
        }

        // クリティカルの判定はNext(100)だけを使う。NextDoubleが引かれたら判定の仕様が変わったということなので、例外にして気づけるようにする
        public double NextDouble() => throw new System.NotSupportedException();

        public int Next(int maxExclusive)
        {
            if (maxExclusive == 100)
            {
                CriticalCalls++;
                return _critRoll;
            }
            return 0;
        }
    }
}
