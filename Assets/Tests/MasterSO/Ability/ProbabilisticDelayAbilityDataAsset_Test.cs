using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 確率で行動順を1つ遅延する追加効果(ProbabilisticDelayAbilityDataAsset、例: 超音波)を検証する。
// 根拠: Notion チケット#321「実装方針」。
//   - フィールドは [Range(0,1)] float Probability
//   - ApplyAdditionalEffectで、targetIdsの順に、生きている対象ごとに乱数(NextDouble)を1回引き、
//     NextDouble() < Probability なら turnOrderCalculator.Delay(対象, characters) で行動順を1つ遅延する
//   - 倒れている対象には引かない・遅延しない
//   - Probability=0なら一度も遅延せず、1なら必ず遅延する(NextDoubleは1未満なので)
// 前提(シグネチャ):
//   AbilityDataAsset.ApplyAdditionalEffect(userId, targetIds, statusEffectManager, turnOrderCalculator, characters, IRandomSource random)
//   IRandomSource.NextDouble() (0以上1未満)
// 遅延したかどうかは、対象のNextTurnCount(行動ゲージ)が発動前から変わったかで判定する
// (Delayは次に動く別キャラの直後に来るようゲージを書き換える。遅延しなければゲージは触られない)。
public class ProbabilisticDelayAbilityDataAsset_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    TurnOrderCalculator _turnOrderCalculator;
    IReadOnlyList<CharacterStatus> _characters;
    List<CharacterStatus> _allies;
    List<CharacterStatus> _enemies;
    CharacterStatus _user;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext();
        _user = _allies[0];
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

    // ---- 確率の境界(NextDouble() < Probability) ----

    // 乱数がProbabilityよりわずかに小さければ遅延する
    [Test]
    public void 乱数がProbabilityより小さければ遅延する()
    {
        var ability = CreateAbility(probability: 0.5f);
        var before = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.49), _enemies[0]);

        Assert.AreNotEqual(before, _enemies[0].NextTurnCount);
    }

    // 乱数がProbabilityとちょうど等しいときは遅延しない(判定は「未満」であって「以下」ではない)
    [Test]
    public void 乱数がProbabilityと等しければ遅延しない()
    {
        var ability = CreateAbility(probability: 0.5f);
        var before = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.5), _enemies[0]);

        Assert.AreEqual(before, _enemies[0].NextTurnCount);
    }

    // 乱数がProbabilityより大きければ遅延しない
    [Test]
    public void 乱数がProbabilityより大きければ遅延しない()
    {
        var ability = CreateAbility(probability: 0.5f);
        var before = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.51), _enemies[0]);

        Assert.AreEqual(before, _enemies[0].NextTurnCount);
    }

    // Probabilityが0.5以外(0.25)でも、その値が境界になる(0.5を決め打ちしていない)
    [TestCase(0.24, true)]
    [TestCase(0.25, false)]
    [TestCase(0.26, false)]
    public void Probabilityが0_25のときの境界(double draw, bool expectedDelayed)
    {
        var ability = CreateAbility(probability: 0.25f);
        var before = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(draw), _enemies[0]);

        Assert.AreEqual(expectedDelayed, before != _enemies[0].NextTurnCount);
    }

    // ---- Probability = 0 / 1 ----

    // Probability=0なら、乱数が最小値(0.0)でも遅延しない
    [Test]
    public void Probabilityが0なら乱数が0でも遅延しない()
    {
        var ability = CreateAbility(probability: 0f);
        var before = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.0), _enemies[0]);

        Assert.AreEqual(before, _enemies[0].NextTurnCount);
    }

    // Probability=0なら、複数の対象のどれも遅延しない
    [Test]
    public void Probabilityが0なら全対象が遅延しない()
    {
        var ability = CreateAbility(probability: 0f);
        var before = _enemies.Select(e => e.NextTurnCount).ToList();

        Apply(ability, new FakeRandomSource(0.0, 0.0), _enemies[0], _enemies[1]);

        CollectionAssert.AreEqual(before, _enemies.Select(e => e.NextTurnCount).ToList());
    }

    // Probability=1なら、乱数が1未満の最大近く(0.999999)でも遅延する(NextDoubleは1未満)
    [Test]
    public void Probabilityが1なら乱数が1未満の最大近くでも遅延する()
    {
        var ability = CreateAbility(probability: 1f);
        var before = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.999999), _enemies[0]);

        Assert.AreNotEqual(before, _enemies[0].NextTurnCount);
    }

    // Probability=1なら、複数の対象が全員遅延する
    [Test]
    public void Probabilityが1なら全対象が遅延する()
    {
        var ability = CreateAbility(probability: 1f);
        var before = _enemies.Select(e => e.NextTurnCount).ToList();

        Apply(ability, new FakeRandomSource(0.999999, 0.999999), _enemies[0], _enemies[1]);

        Assert.AreNotEqual(before[0], _enemies[0].NextTurnCount);
        Assert.AreNotEqual(before[1], _enemies[1].NextTurnCount);
    }

    // ---- 引く回数と順序 ----

    // 生きている対象1人につき、乱数を1回だけ引く
    [Test]
    public void 生きている対象1人につき乱数を1回引く()
    {
        var ability = CreateAbility(probability: 0.5f);
        var random = new FakeRandomSource(0.9, 0.9);

        Apply(ability, random, _enemies[0]);

        Assert.AreEqual(1, random.DrawCount);
    }

    // 生きている対象が2人なら、乱数は2回引く(全体でまとめて1回ではない)
    [Test]
    public void 生きている対象が2人なら乱数を2回引く()
    {
        var ability = CreateAbility(probability: 0.5f);
        var random = new FakeRandomSource(0.9, 0.9);

        Apply(ability, random, _enemies[0], _enemies[1]);

        Assert.AreEqual(2, random.DrawCount);
    }

    // 乱数はtargetIdsの順に割り当てられる(1番目の値が先頭の対象、2番目の値が次の対象。先頭だけ遅延する並び)
    [Test]
    public void 乱数はtargetIdsの順に割り当てられる_先頭だけ遅延()
    {
        var ability = CreateAbility(probability: 0.5f);
        var before = _enemies.Select(e => e.NextTurnCount).ToList();

        Apply(ability, new FakeRandomSource(0.1, 0.9), _enemies[0], _enemies[1]);

        Assert.AreNotEqual(before[0], _enemies[0].NextTurnCount);
        Assert.AreEqual(before[1], _enemies[1].NextTurnCount);
    }

    // 乱数はtargetIdsの順に割り当てられる(2番目の対象だけ遅延する並び)
    [Test]
    public void 乱数はtargetIdsの順に割り当てられる_2番目だけ遅延()
    {
        var ability = CreateAbility(probability: 0.5f);
        var before = _enemies.Select(e => e.NextTurnCount).ToList();

        Apply(ability, new FakeRandomSource(0.9, 0.1), _enemies[0], _enemies[1]);

        Assert.AreEqual(before[0], _enemies[0].NextTurnCount);
        Assert.AreNotEqual(before[1], _enemies[1].NextTurnCount);
    }

    // targetIdsの並びを入れ替えると、乱数の割り当ても入れ替わる(引く順はキャラの並びではなくtargetIdsの並び)
    [Test]
    public void targetIdsの並びを入れ替えると乱数の割り当ても入れ替わる()
    {
        var ability = CreateAbility(probability: 0.5f);
        var before = _enemies.Select(e => e.NextTurnCount).ToList();

        Apply(ability, new FakeRandomSource(0.1, 0.9), _enemies[1], _enemies[0]);

        Assert.AreNotEqual(before[1], _enemies[1].NextTurnCount);
        Assert.AreEqual(before[0], _enemies[0].NextTurnCount);
    }

    // ---- 倒れた対象 ----

    // 倒れている対象は、乱数が必ず当たる値(0.0)でも遅延しない
    [Test]
    public void 倒れた対象は遅延しない()
    {
        var ability = CreateAbility(probability: 1f);
        _enemies[0].SetCurrentHp(0);
        var before = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.0), _enemies[0]);

        Assert.AreEqual(before, _enemies[0].NextTurnCount);
    }

    // 倒れている対象には乱数を引かない
    [Test]
    public void 倒れた対象には乱数を引かない()
    {
        var ability = CreateAbility(probability: 1f);
        _enemies[0].SetCurrentHp(0);
        var random = new FakeRandomSource(0.0);

        Apply(ability, random, _enemies[0]);

        Assert.AreEqual(0, random.DrawCount);
    }

    // 対象の一部だけ倒れているとき、乱数は生きている対象の数だけ引く
    [Test]
    public void 一部が倒れていれば生きている数だけ乱数を引く()
    {
        var ability = CreateAbility(probability: 1f);
        _enemies[0].SetCurrentHp(0);
        var random = new FakeRandomSource(0.0, 0.0);

        Apply(ability, random, _enemies[0], _enemies[1]);

        Assert.AreEqual(1, random.DrawCount);
    }

    // 倒れた対象が先頭にいても、乱数の1番目の値は最初の生きている対象に使われる(倒れた対象の分は消費されない)
    [Test]
    public void 倒れた対象は乱数の順番を消費しない()
    {
        var ability = CreateAbility(probability: 0.5f);
        _enemies[0].SetCurrentHp(0);
        var before = _enemies[1].NextTurnCount;

        // 1番目の値(0.1)が生きている_enemies[1]に使われて遅延する。倒れた対象に消費されると2番目の値(0.9)になり遅延しない
        Apply(ability, new FakeRandomSource(0.1, 0.9), _enemies[0], _enemies[1]);

        Assert.AreNotEqual(before, _enemies[1].NextTurnCount);
    }

    // 倒れた対象は遅延しないが、同時に指定した生きている対象は遅延する
    [Test]
    public void 一部が倒れていても生きている対象は遅延する()
    {
        var ability = CreateAbility(probability: 1f);
        _enemies[0].SetCurrentHp(0);
        var deadBefore = _enemies[0].NextTurnCount;
        var aliveBefore = _enemies[1].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.0, 0.0), _enemies[0], _enemies[1]);

        Assert.AreEqual(deadBefore, _enemies[0].NextTurnCount);
        Assert.AreNotEqual(aliveBefore, _enemies[1].NextTurnCount);
    }

    // 対象が全員倒れていれば、乱数を一度も引かず、誰も遅延しない
    [Test]
    public void 対象が全員倒れていれば何も起きない()
    {
        var ability = CreateAbility(probability: 1f);
        _enemies[0].SetCurrentHp(0);
        _enemies[1].SetCurrentHp(0);
        var before = _enemies.Select(e => e.NextTurnCount).ToList();
        var random = new FakeRandomSource(0.0, 0.0);

        Apply(ability, random, _enemies[0], _enemies[1]);

        Assert.AreEqual(0, random.DrawCount);
        CollectionAssert.AreEqual(before, _enemies.Select(e => e.NextTurnCount).ToList());
    }

    // ---- 対象の一覧が空 ----

    // 対象の一覧が空なら、例外にならず乱数も引かない
    [Test]
    public void 対象の一覧が空なら乱数を引かず例外にもならない()
    {
        var ability = CreateAbility(probability: 1f);
        var random = new FakeRandomSource(0.0);

        Assert.DoesNotThrow(() => Apply(ability, random));

        Assert.AreEqual(0, random.DrawCount);
    }

    // ---- 遅延の範囲 ----

    // 遅延するのは対象だけで、対象に含まれないキャラ(使用者・味方・指定しなかった敵)のゲージは変わらない
    [Test]
    public void 対象以外のキャラのゲージは変わらない()
    {
        var ability = CreateAbility(probability: 1f);
        var userBefore = _user.NextTurnCount;
        var allyBefore = _allies[1].NextTurnCount;
        var otherEnemyBefore = _enemies[1].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.0), _enemies[0]);

        Assert.AreEqual(userBefore, _user.NextTurnCount);
        Assert.AreEqual(allyBefore, _allies[1].NextTurnCount);
        Assert.AreEqual(otherEnemyBefore, _enemies[1].NextTurnCount);
    }

    // 遅延すると、最初に動くはずだった対象は、行動順の予測で先頭から外れる
    [Test]
    public void 遅延すると行動順の予測で先頭から外れる()
    {
        var ability = CreateAbility(probability: 1f);
        var target = _enemies[0]; // 速度が最も速く、最初に動く
        Assert.AreEqual(target, _turnOrderCalculator.Simulate(_characters, 1)[0].Actor, "前提: 対象が最初に行動する");

        Apply(ability, new FakeRandomSource(0.0), target);

        Assert.AreNotEqual(target, _turnOrderCalculator.Simulate(_characters, 1)[0].Actor);
    }

    // ---- 乱数の差し替え ----

    // 同じアセット・同じ対象でも、渡す乱数が違えば結果が違う(乱数は引数で差し替えられる。アセットが自前で乱数を持たない)
    [Test]
    public void 渡す乱数によって結果が変わる()
    {
        var ability = CreateAbility(probability: 0.5f);
        var initial = _enemies[0].NextTurnCount;
        Apply(ability, new FakeRandomSource(0.9), _enemies[0]);
        var afterNotDelayed = _enemies[0].NextTurnCount;

        Apply(ability, new FakeRandomSource(0.1), _enemies[0]);
        var afterDelayed = _enemies[0].NextTurnCount;

        Assert.AreEqual(initial, afterNotDelayed);
        Assert.AreNotEqual(initial, afterDelayed);
    }

    // 判定には渡した乱数のNextDouble()を使う(Next(int)ではない)
    [Test]
    public void 渡した乱数のNextDoubleだけが使われる()
    {
        var ability = CreateAbility(probability: 0.5f);
        var random = new FakeRandomSource(0.9);

        Apply(ability, random, _enemies[0]);

        Assert.AreEqual(1, random.DrawCount);
        Assert.AreEqual(0, random.IntDrawCount);
    }

    // ---- helpers ----

    void Apply(ProbabilisticDelayAbilityDataAsset ability, IRandomSource random, params CharacterStatus[] targets) =>
        ability.ApplyAdditionalEffect(_user.Id, targets.Select(t => t.Id).ToList(), _statusEffectManager, _turnOrderCalculator, _characters, random);

    ProbabilisticDelayAbilityDataAsset CreateAbility(float probability)
    {
        var asset = ScriptableObject.CreateInstance<ProbabilisticDelayAbilityDataAsset>();
        asset.Probability = probability;
        _created.Add(asset);
        return asset;
    }

    // 味方2人(速度10)と敵2人(速度20・15)。敵はどちらも行動順の予測の中で別キャラを挟んで現れるので、遅延できる
    void CreateContext()
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < 2; i++)
        {
            var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            asset.Name = $"味方{i}";
            asset.Speed = 10f;
            asset.HP = 100;
            EnsureId(asset);
            _created.Add(asset);
            playerPairs.Add(new PlayerDataPositionPair(asset, i));
        }

        var enemySpeeds = new[] { 20f, 15f };
        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemySpeeds.Length; i++)
        {
            var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            asset.Name = $"敵{i}";
            asset.Speed = enemySpeeds[i];
            asset.HP = 100;
            EnsureId(asset);
            _created.Add(asset);
            enemyPairs.Add(new EnemyDataPositionPair(asset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, _turnOrderCalculator);
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);

        _characters = battleMemberManager.Characters;
        _allies = _characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        _enemies = _characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // NextDoubleの結果をテストから順番に決められる乱数。引いた回数を記録する。用意した値より多く引かれたらテストを失敗させる
    class FakeRandomSource : IRandomSource
    {
        readonly Queue<double> _values;

        public FakeRandomSource(params double[] values)
        {
            _values = new Queue<double>(values);
        }

        public int DrawCount { get; private set; }
        public int IntDrawCount { get; private set; }

        public double NextDouble()
        {
            DrawCount++;
            Assert.IsNotEmpty(_values, "用意した乱数の値より多く引かれた");
            return _values.Dequeue();
        }

        public int Next(int maxExclusive)
        {
            IntDrawCount++;
            return 0;
        }
    }
}
