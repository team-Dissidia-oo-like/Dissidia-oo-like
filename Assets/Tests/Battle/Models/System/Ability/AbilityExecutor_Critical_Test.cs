using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// クリティカル(ヒットごと・対象ごとの判定、1.5倍、軽減・守備との掛け順と丸め、IsCriticalの表示)が AbilityExecutor で正しく動くことの検証。
// 根拠: Spec-Documents(ticket/329、PR #77) システム/アビリティ実行.md「クリティカル」「全体の流れ」「登場クラス」「テストで保証されている挙動」、
//       設計判断/アビリティ実行.md D-212(ヒットごと・対象ごと)・D-213(守備の後に耐性・軽減と同じ掛け算、丸めは最後の1回)・D-214(IRandomSourceを技を選んだ時点に、率0%は引かない)・
//       D-219(IsCriticalをヒットの内訳に載せる。合計には印を付けない)・D-220(敵も同じ仕組み)、設計判断/状態効果/個別効果.md D-215(率は加算、0〜100%)
// 設計書から決めきれず、こう仮定した点は CriticalBattleFixture の冒頭を参照(Execute の IRandomSource の位置、CriticalRateBuffDataAsset のメンバー名、IsCritical の型)。
// そのほか:
// - 判定は Next(100) < 率(%) (率は0〜1を100倍した整数%)。率0.4なら乱数39は通り、40は通らない
// - 守備力で0になるヒットの IsCritical が true か false かは設計書に書かれていないので、ダメージが0であることだけを確かめる
// 共通の数値: 使用者の攻撃力20・威力20・対象の守備力0 → クリティカルでない1発は40、クリティカルなら60
public class AbilityExecutor_Critical_Test
{
    CriticalBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _user;  // 攻撃する側(味方0)。クリティカル率のバフを付ける
    CharacterStatus _t0;    // 敵0
    CharacterStatus _t1;    // 敵1

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 1, enemyCount: 2);
        _state = new AbilityMotionState();
        _user = _f.Players[0];
        _t0 = _f.Enemies[0];
        _t1 = _f.Enemies[1];
        _user.Attack = CriticalBattleFixture.UserAttack;
        _f.Base.AssertParticipants(_user, _t0, _t1);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 率が0%のとき ----

    // クリティカル率を上げる効果が無ければ、乱数を1度も引かず、全ヒットが通常のダメージで非クリティカル
    [Test]
    public void Execute_率0パーセントなら乱数を引かず全ヒットが通常のダメージ()
    {
        var request = _f.Execute(_f.CreateSingleAbility(attackCount: 3), _user, _state, _t0);

        Assert.IsEmpty(_f.Random.Calls, "率が0%の組は乱数を引かないはず");
        CollectionAssert.AreEqual(new[] { 40, 40, 40 }, CriticalBattleFixture.Damages(request, _t0));
        CollectionAssert.AreEqual(new[] { false, false, false }, CriticalBattleFixture.CriticalFlags(request, _t0));
    }

    // 全体攻撃(複数ヒット・複数対象)でも、率が0%なら乱数を引かない
    [Test]
    public void Execute_全体攻撃でも率0パーセントなら乱数を引かない()
    {
        var request = _f.Execute(_f.CreateAllAbility(attackCount: 2), _user, _state);

        Assert.IsEmpty(_f.Random.Calls);
        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsCritical));
    }

    // クリティカル率のバフは使用者の率だけを上げる。対象が持っていても、使用者の率は0%のまま
    [Test]
    public void Execute_対象が持つ率のバフは使用者の率を上げない()
    {
        _f.Give(_t0, _f.CreateCriticalRateBuff("率", 1f, onlyWhenTargetHasNoBuffs: false));

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsEmpty(_f.Random.Calls);
        Assert.AreEqual(CriticalBattleFixture.NormalDamage, CriticalBattleFixture.HitOf(request, 0, _t0).Damage);
    }

    // ---- 判定と倍率 ----

    // 率が正で判定を通ったヒットは、ダメージが1.5倍(40 → 60)になりIsCriticalが立つ。乱数は Next(100) を1回引く
    [Test]
    public void Execute_判定を通ったヒットは1_5倍でIsCriticalが立つ()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        var hit = CriticalBattleFixture.HitOf(request, 0, _t0);
        Assert.AreEqual(CriticalBattleFixture.CriticalDamage, hit.Damage);
        Assert.IsTrue(hit.IsCritical);
        CollectionAssert.AreEqual(new[] { 100 }, _f.Random.Calls);
    }

    // 率が正でも判定を通らなかったヒットは、通常のダメージで非クリティカル(乱数は引く)
    [Test]
    public void Execute_判定を通らなかったヒットは通常のダメージ()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(99);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        var hit = CriticalBattleFixture.HitOf(request, 0, _t0);
        Assert.AreEqual(CriticalBattleFixture.NormalDamage, hit.Damage);
        Assert.IsFalse(hit.IsCritical);
        Assert.AreEqual(1, _f.Random.Calls.Count);
    }

    // 率40%の境界: 乱数 0・39 は通り、40・99 は通らない(Next(100) < 40)
    [TestCase(0, true)]
    [TestCase(39, true)]
    [TestCase(40, false)]
    [TestCase(99, false)]
    public void Execute_率40パーセントの判定の境界(int roll, bool expectedCritical)
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(roll);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.AreEqual(expectedCritical, CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // 率1%(1%刻みの最小)の境界: 乱数 0 だけが通る
    [TestCase(0, true)]
    [TestCase(1, false)]
    public void Execute_率1パーセントの判定の境界(int roll, bool expectedCritical)
    {
        GiveRate(0.01f);
        _f.Random.Enqueue(roll);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.AreEqual(expectedCritical, CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // 率100%なら、乱数が最大の99でも必ず通る(率が100%でも乱数は引く)
    [Test]
    public void Execute_率100パーセントなら乱数99でも通る()
    {
        GiveRate(1f);
        _f.Random.Enqueue(99);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
        Assert.AreEqual(1, _f.Random.Calls.Count);
    }

    // 同じ種類の率のバフが複数付くと足し合わせる(40% + 40% = 80%): 乱数79は通り、80は通らない
    [TestCase(79, true)]
    [TestCase(80, false)]
    public void Execute_率のバフは加算される(int roll, bool expectedCritical)
    {
        GiveRate(0.4f);
        GiveRate(0.4f);
        _f.Random.Enqueue(roll);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.AreEqual(expectedCritical, CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // 率の合計は100%で頭打ち(60% + 60% = 120% → 100%)。乱数99でも通り、判定は壊れない
    [Test]
    public void Execute_率の合計は100パーセントで頭打ちになる()
    {
        GiveRate(0.6f);
        GiveRate(0.6f);
        _f.Random.Enqueue(99);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // ---- ヒットごと・対象ごと ----

    // 3ヒットの技は3回判定され、ヒットごとに結果が違ってよい(クリティカル・通常・クリティカル)
    [Test]
    public void Execute_ヒットごとに別々に判定される()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(0, 99, 0);

        var request = _f.Execute(_f.CreateSingleAbility(attackCount: 3), _user, _state, _t0);

        CollectionAssert.AreEqual(new[] { 60, 40, 60 }, CriticalBattleFixture.Damages(request, _t0));
        CollectionAssert.AreEqual(new[] { true, false, true }, CriticalBattleFixture.CriticalFlags(request, _t0));
        Assert.AreEqual(3, _f.Random.Calls.Count);
    }

    // 全体攻撃は対象ごとに別々に判定される。乱数の順はヒット→対象(h0の敵0, h0の敵1, h1の敵0, h1の敵1)
    [Test]
    public void Execute_全体攻撃は対象ごと_ヒットごとに別々に判定される()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(0, 99, 99, 0);

        var request = _f.Execute(_f.CreateAllAbility(attackCount: 2), _user, _state);

        CollectionAssert.AreEqual(new[] { true, false }, CriticalBattleFixture.CriticalFlags(request, _t0));
        CollectionAssert.AreEqual(new[] { false, true }, CriticalBattleFixture.CriticalFlags(request, _t1));
        Assert.AreEqual(4, _f.Random.Calls.Count);
    }

    // 乱数を引く順は「ヒット→対象」。最初の2回の乱数が通ると、1ヒット目の2体がクリティカルになる(対象→ヒットの順なら敵0の2ヒットになる)
    [Test]
    public void Execute_乱数を引く順はヒットの次に対象()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(0, 0, 99, 99);

        var request = _f.Execute(_f.CreateAllAbility(attackCount: 2), _user, _state);

        CollectionAssert.AreEqual(new[] { true, false }, CriticalBattleFixture.CriticalFlags(request, _t0));
        CollectionAssert.AreEqual(new[] { true, false }, CriticalBattleFixture.CriticalFlags(request, _t1));
    }

    // 判定は技を選んだ時点で全ヒット分を済ませる: Execute の直後(NotifyHit の前)に、ヒット数×対象数ぶん引き終わっている
    [Test]
    public void Execute_判定は技を選んだ時点で全ヒット分を済ませる()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(99, 99, 99, 99);

        _f.Execute(_f.CreateAllAbility(attackCount: 2), _user, _state);

        Assert.AreEqual(4, _f.Random.Calls.Count);
        Assert.IsTrue(_f.Random.Calls.All(max => max == 100));
    }

    // ---- 守備・耐性・軽減との掛け順と丸め ----

    // 守備力で0になるヒットは、クリティカルでも0のまま(負のダメージ・回復にならない)。HPも減らない
    [Test]
    public void Execute_守備で0になるヒットはクリティカルでも0のまま()
    {
        _t0.Defense = 100f;
        GiveRate(1f);
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);
        _state.NotifyHit();

        Assert.AreEqual(0, CriticalBattleFixture.HitOf(request, 0, _t0).Damage);
        Assert.AreEqual(ReductionBattleFixture.Hp, _t0.CurrentHp.CurrentValue);
    }

    // 倍率は守備力を引いた後のダメージに掛ける(クリティカルが守備力を削らない): (20+20-10) × 1.5 = 45(威力と攻撃力に先に掛けると 50)
    [Test]
    public void Execute_倍率は守備力を引いた後に掛かる()
    {
        _t0.Defense = 10f;
        GiveRate(1f);
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.AreEqual(45, CriticalBattleFixture.HitOf(request, 0, _t0).Damage);
    }

    // 丸めは最後の1回だけ: 威力23 → 基礎43、反撃の構え(0.95)とクリティカル(1.5)で 43×0.95×1.5=61.275 → 61。
    // 軽減後に丸めてから掛けると 41×1.5=61.5 → 62 になってしまう
    [Test]
    public void Execute_丸めはクリティカルを掛けた後の1回だけ()
    {
        _f.Base.Manager.TryApply(_t0.Id, _f.Base.CreateCounterStance(), _t0);
        GiveRate(1f);
        _f.Random.Enqueue(0);
        var ability = _f.Base.CreateAbility(AbilityTarget.Single, 23f);

        var request = _f.Execute(ability, _user, _state, _t0);

        Assert.AreEqual(61, CriticalBattleFixture.HitOf(request, 0, _t0).Damage);
    }

    // 気合(0.7)とクリティカル(1.5)は掛け算: 40 × 0.7 × 1.5 = 42
    [Test]
    public void Execute_気合とクリティカルは掛け算で重なる()
    {
        _f.Base.Manager.TryApply(_t0.Id, _f.Base.CreateFocus(), _t0);
        GiveRate(1f);
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.AreEqual(42, CriticalBattleFixture.HitOf(request, 0, _t0).Damage);
    }

    // 守備力・属性耐性・攻撃タイプ耐性・軽減・クリティカルがすべて掛け合わさる:
    // (20+20-10) × (1-0.5) × (1-0.2) × 0.7 × 1.5 = 12.6 → 13(クリティカルが出なければ 8.4 → 8)
    [Test]
    public void Execute_守備と耐性と軽減とクリティカルがすべて掛け合わさる()
    {
        _t0.Defense = 10f;
        _t0.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.5f },
        };
        _t0.AttackTypeResistance = new List<AttackTypeResistanceEntry>
        {
            new AttackTypeResistanceEntry { Type = AttackType.Melee, Value = 0.2f },
        };
        _f.Base.Manager.TryApply(_t0.Id, _f.Base.CreateFocus(), _t0);
        GiveRate(1f);
        _f.Random.Enqueue(0);
        var ability = _f.Base.CreateAbility(AbilityTarget.Single, CriticalBattleFixture.Power, attribute: AttributeType.Fire, attackType: AttackType.Melee);

        var request = _f.Execute(ability, _user, _state, _t0);

        Assert.AreEqual(13, CriticalBattleFixture.HitOf(request, 0, _t0).Damage);
    }

    // 気合は最初の1ヒットだけに掛かる(クリティカルでも同じ)。1ヒット目がクリティカルなら 42、2ヒット目は気合が外れた通常の 40
    [Test]
    public void Execute_気合の軽減は最初の1ヒットだけでクリティカルでも変わらない()
    {
        _f.Base.Manager.TryApply(_t0.Id, _f.Base.CreateFocus(), _t0);
        GiveRate(0.4f);
        _f.Random.Enqueue(0, 99);

        var request = _f.Execute(_f.CreateSingleAbility(attackCount: 2), _user, _state, _t0);

        CollectionAssert.AreEqual(new[] { 42, 40 }, CriticalBattleFixture.Damages(request, _t0));
    }

    // ---- 表示・HP・合計 ----

    // IsCritical は NotifyHit が流す OnHit の内訳にそのまま載り、数値もクリティカル後の値
    [Test]
    public void NotifyHit_OnHitの内訳にIsCriticalとクリティカル後の数値が載る()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(0, 99);
        _f.Execute(_f.CreateSingleAbility(attackCount: 2), _user, _state, _t0);
        var notified = new List<AbilityHitTargetDamage>();
        using var subscription = _state.OnHit.Subscribe(damages => notified.AddRange(damages));

        _state.NotifyHit();
        _state.NotifyHit();

        CollectionAssert.AreEqual(new[] { 60, 40 }, notified.Select(d => d.Damage));
        CollectionAssert.AreEqual(new[] { true, false }, notified.Select(d => d.IsCritical));
    }

    // HPが減る量も、要求に載ったクリティカル後の値と同じ(表示・HPが判定済みの同じ値を使う)
    [Test]
    public void NotifyHit_HPはクリティカル後のダメージだけ減る()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(0);
        _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        _state.NotifyHit();

        Assert.AreEqual(ReductionBattleFixture.Hp - CriticalBattleFixture.CriticalDamage, _t0.CurrentHp.CurrentValue);
    }

    // 終了時の合計ダメージはクリティカル後の値の合計(60 + 40)で、合計には印(IsCritical)を付けない
    [Test]
    public void NotifyMotionFinished_合計はクリティカル後の合計で印は付かない()
    {
        GiveRate(0.4f);
        _f.Random.Enqueue(0, 99);
        _f.Execute(_f.CreateSingleAbility(attackCount: 2), _user, _state, _t0);
        IReadOnlyList<AbilityHitTargetDamage> total = null;
        using var subscription = _state.OnMotionFinished.Subscribe(damages => total = damages);

        _state.NotifyHit();
        _state.NotifyHit();
        _state.NotifyMotionFinished();

        var entry = total.Single(d => d.Target == _t0);
        Assert.AreEqual(100, entry.Damage);
        Assert.IsFalse(entry.IsCritical);
    }

    // ---- 敵の攻撃 ----

    // 敵も同じ仕組みで判定する: 率を上げるバフを持った敵が味方を攻撃すると、クリティカルが出る
    [Test]
    public void Execute_敵が使用者でも同じ仕組みでクリティカルが出る()
    {
        var enemy = _t0;
        var player = _user;
        enemy.Attack = CriticalBattleFixture.UserAttack;
        _f.Give(enemy, _f.CreateCriticalRateBuff("敵の率", 0.4f, onlyWhenTargetHasNoBuffs: false));
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), enemy, _state, player);

        var hit = CriticalBattleFixture.HitOf(request, 0, player);
        Assert.AreEqual(CriticalBattleFixture.CriticalDamage, hit.Damage);
        Assert.IsTrue(hit.IsCritical);
    }

    // 敵がクリティカル率を上げる手段を持たなければ(率0%)、味方の攻撃を受けても乱数を引かず、クリティカルは出ない
    [Test]
    public void Execute_率を上げる手段が無い敵はクリティカルしない()
    {
        _t0.Attack = CriticalBattleFixture.UserAttack;

        var request = _f.Execute(_f.CreateSingleAbility(attackCount: 3), _t0, _state, _user);

        Assert.IsEmpty(_f.Random.Calls);
        CollectionAssert.AreEqual(new[] { false, false, false }, CriticalBattleFixture.CriticalFlags(request, _user));
    }

    // ---- helpers ----

    // 使用者にクリティカル率を rate だけ上げる無条件のバフを付ける(同じ rate を2つ付けるときも別名にして、別の効果として積む)
    int _rateBuffSeq;
    void GiveRate(float rate)
    {
        _f.Give(_user, _f.CreateCriticalRateBuff($"率{_rateBuffSeq++}", rate, onlyWhenTargetHasNoBuffs: false));
    }
}
