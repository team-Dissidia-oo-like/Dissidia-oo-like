using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AbilityExecutor.Executeが、追加効果(ApplyAdditionalEffect)へ乱数(IRandomSource)を渡すことを検証する。
// 根拠: Notion チケット#321「実装方針」
//   - AbilityExecutor.Executeの最後に省略可能な IRandomSource random = null を足し、追加効果の呼び出しへ渡す
//   - 未指定(null)のときは、AbilityExecutorが持つ共有のSystemRandomSourceを使う
//   - Executeを呼ぶ既存テストの呼び出しは変えない(引数を省略できる)
// 前提(シグネチャ):
//   AbilityExecutor.Execute(ability, user, characters, statusEffectManager, specialParameterManager, turnOrderCalculator,
//       abilityMotionState, CharacterStatus selectedTarget = null, IRandomSource random = null)
//   AbilityDataAsset.ApplyAdditionalEffect(..., IRandomSource random)
public class AbilityExecutor_AdditionalEffectRandom_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _user;
    List<CharacterStatus> _enemies;
    IReadOnlyList<CharacterStatus> _characters;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext();
        _abilityMotionState = new AbilityMotionState();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // ---- 渡した乱数が追加効果に届く ----

    // Executeに渡した乱数が、追加効果にそのまま(同じインスタンスで)渡る
    [Test]
    public void 渡した乱数が追加効果にそのまま渡る()
    {
        var ability = CreateAbility<RandomTrackingAbilityDataAsset>();
        var random = new FakeRandomSource();
        Execute(ability, random);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreSame(random, ability.LastRandom);
    }

    // 2回のExecuteで別々の乱数を渡せば、それぞれの追加効果には各自の乱数が渡る(前回の乱数が残らない)
    [Test]
    public void 別の乱数を渡せば追加効果にはそちらが渡る()
    {
        var ability = CreateAbility<RandomTrackingAbilityDataAsset>();
        var first = new FakeRandomSource();
        var second = new FakeRandomSource();
        Execute(ability, first);
        _abilityMotionState.NotifyAdditionalEffect();
        _abilityMotionState.NotifyMotionFinished();

        Execute(ability, second);
        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreSame(second, ability.LastRandom);
    }

    // 追加効果が発動するまでは、Executeの時点で渡した乱数を引かない(乱数を引くのは発動の瞬間)
    [Test]
    public void Execute時点では乱数を引かない()
    {
        var ability = CreateAbility<ProbabilisticDelayAbilityDataAsset>();
        ability.Probability = 1f;
        var random = new FakeRandomSource(0.0);

        Execute(ability, random);

        Assert.AreEqual(0, random.DrawCount);
    }

    // ---- 未指定のとき ----

    // 乱数を省略してもExecuteは動き、追加効果にはnullではない乱数が渡る
    [Test]
    public void 乱数を省略するとnullでない乱数が渡る()
    {
        var ability = CreateAbility<RandomTrackingAbilityDataAsset>();
        Execute(ability);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.IsNotNull(ability.LastRandom);
    }

    // 乱数にnullを明示して渡しても、省略と同じくnullではない乱数が追加効果に渡る
    [Test]
    public void 乱数にnullを渡してもnullでない乱数が渡る()
    {
        var ability = CreateAbility<RandomTrackingAbilityDataAsset>();
        Execute(ability, null);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.IsNotNull(ability.LastRandom);
    }

    // 未指定のとき渡る乱数は本番用のSystemRandomSourceである
    [Test]
    public void 乱数を省略するとSystemRandomSourceが渡る()
    {
        var ability = CreateAbility<RandomTrackingAbilityDataAsset>();
        Execute(ability);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.IsInstanceOf<SystemRandomSource>(ability.LastRandom);
    }

    // 未指定のときの乱数はAbilityExecutorが持つ共有の1つで、Executeのたびに作り直さない
    [Test]
    public void 乱数を省略したときの乱数はExecuteをまたいで共有される()
    {
        var ability = CreateAbility<RandomTrackingAbilityDataAsset>();
        Execute(ability);
        _abilityMotionState.NotifyAdditionalEffect();
        _abilityMotionState.NotifyMotionFinished();
        var firstRandom = ability.LastRandom;

        Execute(ability);
        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreSame(firstRandom, ability.LastRandom);
    }

    // ---- 実際の派生アセット(ProbabilisticDelay)での通し ----

    // 乱数を渡して発動すると、その乱数で決まる(当たる値0.0なら対象が遅延する)
    [Test]
    public void ProbabilisticDelay_当たる乱数を渡すと発動時に遅延する()
    {
        var ability = CreateAbility<ProbabilisticDelayAbilityDataAsset>();
        ability.Probability = 0.5f;
        var target = _enemies[0];
        var before = target.NextTurnCount;
        Execute(ability, new FakeRandomSource(0.0), target);
        Assert.AreEqual(before, target.NextTurnCount, "前提: Executeの時点ではまだ遅延していない");

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreNotEqual(before, target.NextTurnCount);
    }

    // 乱数を渡して発動すると、その乱数で決まる(外れる値0.9なら対象は遅延しない)
    [Test]
    public void ProbabilisticDelay_外れる乱数を渡すと発動時にも遅延しない()
    {
        var ability = CreateAbility<ProbabilisticDelayAbilityDataAsset>();
        ability.Probability = 0.5f;
        var target = _enemies[0];
        var before = target.NextTurnCount;
        Execute(ability, new FakeRandomSource(0.9), target);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(before, target.NextTurnCount);
    }

    // 乱数を省略しても、Probability=1なら発動時に必ず遅延する(NextDoubleは1未満なので乱数に依らない)
    [Test]
    public void ProbabilisticDelay_乱数を省略してもProbabilityが1なら遅延する()
    {
        var ability = CreateAbility<ProbabilisticDelayAbilityDataAsset>();
        ability.Probability = 1f;
        var target = _enemies[0];
        var before = target.NextTurnCount;
        Execute(ability, selectedTarget: target);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreNotEqual(before, target.NextTurnCount);
    }

    // 乱数を省略しても、Probability=0なら発動時に遅延しない
    [Test]
    public void ProbabilisticDelay_乱数を省略してもProbabilityが0なら遅延しない()
    {
        var ability = CreateAbility<ProbabilisticDelayAbilityDataAsset>();
        ability.Probability = 0f;
        var target = _enemies[0];
        var before = target.NextTurnCount;
        Execute(ability, selectedTarget: target);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(before, target.NextTurnCount);
    }

    // モーションにNotifyAdditionalEffectが来ないまま終了しても、終了時の追加効果にも渡した乱数が使われる
    [Test]
    public void ProbabilisticDelay_終了時に発動する場合も渡した乱数が使われる()
    {
        var ability = CreateAbility<ProbabilisticDelayAbilityDataAsset>();
        ability.Probability = 0.5f;
        var target = _enemies[0];
        var before = target.NextTurnCount;
        var random = new FakeRandomSource(0.0);
        Execute(ability, random, target);
        _abilityMotionState.NotifyHit();

        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, random.DrawCount);
        Assert.AreNotEqual(before, target.NextTurnCount);
    }

    // ---- helpers ----

    void Execute(AbilityDataAsset ability, IRandomSource random = null, CharacterStatus selectedTarget = null) =>
        AbilityExecutor.Execute(ability, _user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState,
            selectedTarget, random);

    T CreateAbility<T>() where T : AbilityDataAsset
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.Name = typeof(T).Name;
        asset.Power = 1f;
        asset.AttackCount = 1;
        asset.Target = AbilityTarget.Single;
        _created.Add(asset);
        return asset;
    }

    // 味方1人(速度10)と敵2人(速度20・15)。敵は行動順の予測の中で別キャラを挟んで現れるので、遅延できる
    void CreateContext()
    {
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 10f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var enemySpeeds = new[] { 20f, 15f };
        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemySpeeds.Length; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            enemyAsset.Speed = enemySpeeds[i];
            enemyAsset.HP = 100;
            EnsureId(enemyAsset);
            _created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) }, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, _turnOrderCalculator);
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        _specialParameterManager = new SpecialParameterManager();

        _characters = battleMemberManager.Characters;
        _user = _characters.First(c => c.Team == CharacterTeam.Player);
        _enemies = _characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // ApplyAdditionalEffectに渡された乱数を記録するテスト用アビリティ
    class RandomTrackingAbilityDataAsset : AbilityDataAsset
    {
        public IRandomSource LastRandom { get; private set; }

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            LastRandom = random;
        }
    }

    // NextDoubleの結果をテストから順番に決められる乱数。引いた回数を記録する
    class FakeRandomSource : IRandomSource
    {
        readonly Queue<double> _values;

        public FakeRandomSource(params double[] values)
        {
            _values = new Queue<double>(values);
        }

        public int DrawCount { get; private set; }

        public double NextDouble()
        {
            DrawCount++;
            Assert.IsNotEmpty(_values, "用意した乱数の値より多く引かれた");
            return _values.Dequeue();
        }

        public int Next(int maxExclusive) => 0;
    }
}
