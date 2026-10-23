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

// 敵の手番でBattleLoopがEnemyAbilitySelectorに決めさせ、その結果(アビリティ・対象)をAbilityExecutorに渡すこと、
// nullなら何もしないことを、設計書(Spec-Documents システム/敵AI/README.md)に沿って検証する。
// 設計書に無い前提:
// - BattleLoopのコンストラクタは既存引数の末尾に省略可能な EnemyAbilitySelector を1つ追加した形
// - EnemyAbilitySelectorのコンストラクタは new EnemyAbilitySelector(IRandomSource)、IRandomSourceは int Next(int maxExclusive)
// - AbilityDataAsset.ActivationConditions は AbilityActivationConditionDataAsset[]、発動条件は IsSatisfied(AbilityActivationContext) を上書きする
public class BattleLoop_EnemyAI_Test
{
    // 敵の単体攻撃は、EnemyAbilitySelectorが選んだ対象に実行される(先頭のプレイヤーではなく、乱数で選ばれた2人目にダメージが入る)
    [Test]
    public async Task RunAsync_敵の手番ではEnemyAbilitySelectorが選んだ対象にアビリティを実行する()
    {
        // 生存プレイヤー2人から選ぶときは2人目(添字1)を返す。アビリティ選び(候補1件)には0を返す
        var random = new FakeRandomSource(max => max == 2 ? 1 : 0);
        var (battleLoop, players, abilityMotionState, cleanup) = CreateBattleLoopForEnemyTurn(random, conditionSatisfied: null);
        try
        {
            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);
            // ダメージのHP反映はNotifyHit呼び出し時まで遅延されるため、View完了通知を模擬する
            abilityMotionState.NotifyHit();

            Assert.AreEqual(100, players[0].CurrentHp.CurrentValue, "乱数で選ばれていないプレイヤーにはダメージが入らないはず");
            Assert.AreEqual(90, players[1].CurrentHp.CurrentValue, "乱数で選ばれたプレイヤーにダメージが入るはず");

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // EnemyAbilitySelectorがnullを返した(発動条件が不成立の条件付きアビリティしか無い)敵の手番では、何も実行されない
    [Test]
    public async Task RunAsync_EnemyAbilitySelectorがnullを返したら敵は何もしない()
    {
        var random = new FakeRandomSource(_ => 0);
        var (battleLoop, players, abilityMotionState, cleanup) = CreateBattleLoopForEnemyTurn(random, conditionSatisfied: false);
        try
        {
            var motionRequested = false;
            using var subscription = abilityMotionState.OnMotionRequested.Subscribe(_ => motionRequested = true);

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            Assert.IsFalse(motionRequested, "選ばれたアビリティが無いのでモーションは要求されないはず");
            Assert.AreEqual(100, players[0].CurrentHp.CurrentValue);
            Assert.AreEqual(100, players[1].CurrentHp.CurrentValue);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

    // 敵の手番では、発動条件が成立した条件付きアビリティがEnemyAbilitySelector経由で選ばれ実行される(条件なしの先頭アビリティではない)
    [Test]
    public async Task RunAsync_敵の手番では発動条件が成立したアビリティが実行される()
    {
        var random = new FakeRandomSource(_ => 0);
        var (battleLoop, players, abilityMotionState, cleanup) = CreateBattleLoopForEnemyTurn(random, conditionSatisfied: true);
        try
        {
            AbilityMotionRequest? received = null;
            using var subscription = abilityMotionState.OnMotionRequested.Subscribe(r => received = r);

            using var cts = new CancellationTokenSource();
            var runTask = battleLoop.RunAsync(cts.Token);

            Assert.IsTrue(received.HasValue, "アビリティが実行されていない");
            Assert.AreEqual("条件付き", received.Value.AbilityName);

            await CancelAndAwait(runTask, cts);
        }
        finally
        {
            cleanup();
        }
    }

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

    // 確実に先手を取る速い敵1体と、遅いプレイヤー2人を用意する。
    // conditionSatisfiedがnullなら、敵は条件なしの単体攻撃「条件なし」1つだけを持つ。
    // true/falseなら、敵は発動条件(結果固定)付きの全体攻撃「条件付き」を持ち、trueのときは条件なしの「条件なし」も先頭に持つ
    static (BattleLoop battleLoop, List<CharacterStatus> players, AbilityMotionState abilityMotionState, Action cleanup)
        CreateBattleLoopForEnemyTurn(IRandomSource random, bool? conditionSatisfied)
    {
        var created = new List<UnityEngine.Object>();

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 100f; // プレイヤーより確実に速く、必ず先手になるようにする
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        created.Add(enemyAsset);

        var unconditional = ScriptableObject.CreateInstance<AbilityDataAsset>();
        unconditional.Name = "条件なし";
        unconditional.Power = 10f;
        unconditional.AttackCount = 1;
        unconditional.Target = AbilityTarget.Single;
        unconditional.ActivationConditions = Array.Empty<AbilityActivationConditionDataAsset>();
        created.Add(unconditional);

        if (conditionSatisfied == null)
        {
            enemyAsset.Abilities = new List<AbilityDataAsset> { unconditional };
        }
        else
        {
            var condition = ScriptableObject.CreateInstance<FixedCondition>();
            condition.Result = conditionSatisfied.Value;
            created.Add(condition);

            var conditional = ScriptableObject.CreateInstance<AbilityDataAsset>();
            conditional.Name = "条件付き";
            conditional.Power = 10f;
            conditional.AttackCount = 1;
            conditional.Target = AbilityTarget.All;
            conditional.ActivationConditions = new AbilityActivationConditionDataAsset[] { condition };
            created.Add(conditional);

            enemyAsset.Abilities = conditionSatisfied.Value
                ? new List<AbilityDataAsset> { unconditional, conditional }
                : new List<AbilityDataAsset> { conditional };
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
            new HpStopperManager(battleMemberManager, abilityMotionState), new HpStopperReleaseNoticeState(), new TotalDamagePopupState(),
            new EnemyAbilitySelector(random));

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

    // 判定結果を固定した発動条件
    class FixedCondition : AbilityActivationConditionDataAsset
    {
        public bool Result;
        public override bool IsSatisfied(AbilityActivationContext context) => Result;
    }

    // maxExclusiveごとに返す添字をテストから決められる乱数
    class FakeRandomSource : IRandomSource
    {
        readonly Func<int, int> _picker;

        public FakeRandomSource(Func<int, int> picker)
        {
            _picker = picker;
        }

        public int Next(int maxExclusive) => _picker(maxExclusive);

        public double NextDouble() => throw new NotSupportedException();
    }
}
