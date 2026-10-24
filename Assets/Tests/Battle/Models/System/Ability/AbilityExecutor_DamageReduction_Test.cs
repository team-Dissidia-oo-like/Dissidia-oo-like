using NUnit.Framework;
using R3;
using System.Linq;

// 被ダメージ軽減(気合・反撃の構え)が、アビリティのダメージ計算とHP反映に正しく効くことの検証。
// 根拠: Spec-Documents(ticket/320、PR #73) システム/アビリティ実行.md「被ダメージの軽減」「全体の流れ」「登場クラス」、
//       システム/状態効果/個別効果.md(気合・反撃の構え・複数の軽減は掛け合わせる)、
//       設計判断/アビリティ実行.md D-196(軽減は式に入れ、気合の解除はNotifyHit)、設計判断/状態効果/個別効果.md D-197(乗算)
// 設計書から決めきれず、こう仮定した点:
// - 軽減のアセットは DamageReductionBuffDataAsset(BuffDataAssetの派生)で、Rate(軽減の割合)と ConsumedByHit(1ヒットで解除するか)を代入できる
//   (気合 = Rate 0.3・ConsumedByHit true、反撃の構え = Rate 0.05・ConsumedByHit false)
// - 軽減は StatusEffectManager.TryApply で付けた効果から読まれる(軽減の倍率を引く専用メソッドの名前は設計書に無いので、挙動(ダメージ・HP・効果の有無)だけで検証する)
// - 丸めは従来どおり最後に1回(Math.Round)。期待値は端数が0.5ちょうどにならない値で組む
// 共通の数値: 使用者の攻撃力20・威力20・対象の守備力0 → 軽減なしの1発は40
public class AbilityExecutor_DamageReduction_Test
{
    const float UserAttack = 20f;
    const float Power = 20f;
    const int BaseDamage = 40;  // 20 + 20 - 0
    const int FocusDamage = 28; // 40 × 0.7
    const int CounterStanceDamage = 38; // 40 × 0.95

    ReductionBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _enemy;   // 攻撃する側
    CharacterStatus _target;  // 軽減を持つ側(味方0)
    CharacterStatus _other;   // 全体攻撃で一緒に当たる側(味方1)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 3, enemyCount: 1);
        _state = new AbilityMotionState();
        _enemy = _f.Enemies[0];
        _target = _f.Players[0];
        _other = _f.Players[1];
        _enemy.Attack = UserAttack;
        _f.AssertParticipants(_enemy, _target, _other);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- ダメージの式への軽減の適用 ----

    // 軽減が無ければ、従来どおりの値(基準)
    [Test]
    public void Execute_軽減が無ければ従来どおりのダメージ()
    {
        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 気合は1発のダメージを30%軽減する(40 → 28)
    [Test]
    public void Execute_気合が付いていると1発のダメージが30パーセント軽減される()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(FocusDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 反撃の構えは1発のダメージを5%軽減する(40 → 38)
    [Test]
    public void Execute_反撃の構えが付いていると1発のダメージが5パーセント軽減される()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(CounterStanceDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 軽減の割合の境界: 0なら軽減なし・0.5なら半分・1なら0ダメージ
    [TestCase(0f, 40)]
    [TestCase(0.5f, 20)]
    [TestCase(1f, 0)]
    public void Execute_軽減の割合どおりにダメージが減る(float rate, int expected)
    {
        _f.Manager.TryApply(_target.Id, _f.CreateReductionBuff("軽減テスト", rate, consumedByHit: false, duration: 3), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(expected, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 気合と反撃の構えが重なると加算ではなく掛け算(0.7 × 0.95)で軽減される(40 → 26.6 → 27。加算なら35%減の26)
    [Test]
    public void Execute_気合と反撃の構えは掛け算で重なる()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(27, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 守備力・属性耐性・攻撃タイプ耐性による減り方とも掛け合わせる
    // (20 + 20 - 10) × (1 - 0.5) × (1 - 0.2) × 0.7 = 8.4 → 8
    [Test]
    public void Execute_守備力と耐性と軽減がすべて掛け合わさる()
    {
        _target.Defense = 10f;
        _target.AttributeResistance = new System.Collections.Generic.List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.5f },
        };
        _target.AttackTypeResistance = new System.Collections.Generic.List<AttackTypeResistanceEntry>
        {
            new AttackTypeResistanceEntry { Type = AttackType.Melee, Value = 0.2f },
        };
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        var ability = _f.CreateAbility(AbilityTarget.Single, Power, attribute: AttributeType.Fire, attackType: AttackType.Melee);

        var request = _f.Execute(ability, _enemy, _state, _target);

        Assert.AreEqual(8, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 守備力で元から0ダメージのヒットは、軽減をかけても0未満(回復)にならない
    [Test]
    public void Execute_元から0ダメージのヒットは軽減しても0のまま()
    {
        _target.Defense = 100f;
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(0, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 軽減は受ける側の効果。使用者自身が持つ気合は、使用者が与えるダメージを減らさない
    [Test]
    public void Execute_使用者自身の気合は与えるダメージを減らさない()
    {
        _f.Manager.TryApply(_enemy.Id, _f.CreateFocus(), _enemy);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 軽減はチームを問わない。味方の攻撃を受ける敵の気合でも30%軽減される
    [Test]
    public void Execute_敵が持つ気合も味方の攻撃を軽減する()
    {
        _target.Attack = UserAttack;
        _f.Manager.TryApply(_enemy.Id, _f.CreateFocus(), _enemy);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _target, _state, _enemy);

        Assert.AreEqual(FocusDamage, ReductionBattleFixture.DamageOf(request, 0, _enemy));
    }

    // HPが減る量も、要求に載った軽減後の値と同じ(表示・HP・合計が同じ値を使う)
    [Test]
    public void NotifyHit_HPは軽減後のダメージだけ減る()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        _state.NotifyHit();

        Assert.AreEqual(ReductionBattleFixture.Hp - FocusDamage, _target.CurrentHp.CurrentValue);
    }

    // OnHitで流れるダメージ数値も軽減後の値(軽減前の数値はどこにも出ない)
    [Test]
    public void NotifyHit_OnHitで流れる数値も軽減後の値()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);
        var notified = new System.Collections.Generic.List<int>();
        using var subscription = _state.OnHit.Subscribe(damages => notified.AddRange(damages.Select(d => d.Damage)));

        _state.NotifyHit();

        CollectionAssert.AreEqual(new[] { FocusDamage }, notified);
    }

    // 合計ダメージ(OnMotionFinished)も軽減後の値の合計
    [Test]
    public void NotifyMotionFinished_合計ダメージも軽減後の値の合計()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 2), _enemy, _state, _target);
        System.Collections.Generic.IReadOnlyList<AbilityHitTargetDamage> total = null;
        using var subscription = _state.OnMotionFinished.Subscribe(damages => total = damages);

        _state.NotifyHit();
        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(FocusDamage + BaseDamage, total.Single(d => d.Target == _target).Damage);
    }

    // ---- 気合の解除タイミング ----

    // 技を選んだ時点(Execute直後)では気合は外れない
    [Test]
    public void Execute_技を選んだ瞬間には気合は外れない()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);

        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.IsTrue(_f.Has(_target, focus));
    }

    // 最初のヒットでHPが減る瞬間(NotifyHit)に、気合は外れる
    [Test]
    public void NotifyHit_ヒットの瞬間に気合が外れる()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        _state.NotifyHit();

        Assert.IsFalse(_f.Has(_target, focus));
    }

    // 元から0ダメージのヒットでも、気合は外れる
    [Test]
    public void NotifyHit_元から0ダメージのヒットでも気合は外れる()
    {
        _target.Defense = 100f;
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        _state.NotifyHit();

        Assert.IsFalse(_f.Has(_target, focus));
    }

    // 反撃の構え(1ヒットで解除しない軽減)は、ヒットのあとも付いたまま
    [Test]
    public void NotifyHit_反撃の構えはヒットのあとも残る()
    {
        var counterStance = _f.CreateCounterStance();
        _f.Manager.TryApply(_target.Id, counterStance, _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        _state.NotifyHit();

        Assert.IsTrue(_f.Has(_target, counterStance));
    }

    // 気合を使い切ったあとの攻撃は軽減されない(1回きり)
    [Test]
    public void Execute_気合を使い切ったあとの攻撃は軽減されない()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        var ability = _f.CreateAbility(AbilityTarget.Single, Power);
        _f.Execute(ability, _enemy, _state, _target);
        _state.NotifyHit();
        _state.NotifyMotionFinished();

        var second = _f.Execute(ability, _enemy, _state, _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(second, 0, _target));
    }

    // 持続ターンが先に切れたら、気合は何もせず消える(次の攻撃は軽減されない)
    [Test]
    public void TurnEnded_使われないまま持続ターンが切れた気合は消えて軽減しない()
    {
        var focus = _f.CreateFocus(); // 持続3ターン
        _f.Manager.TryApply(_target.Id, focus, _target);
        _f.TurnManager.EndTurn(_target);
        _f.TurnManager.EndTurn(_target);
        _f.TurnManager.EndTurn(_target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.IsFalse(_f.Has(_target, focus), "前提: 持続ターンが切れて消えている");
        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // ---- 多段ヒット ----

    // 多段ヒットでは、気合は最初の1ヒットだけ軽減する(28, 40, 40)
    [Test]
    public void Execute_多段ヒットでは気合は最初の1ヒットだけ軽減する()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 3), _enemy, _state, _target);

        CollectionAssert.AreEqual(
            new[] { FocusDamage, BaseDamage, BaseDamage },
            Enumerable.Range(0, 3).Select(i => ReductionBattleFixture.DamageOf(request, i, _target)).ToArray());
    }

    // 多段ヒットでは、ヒットごとにHPが軽減後の値ずつ減る(1発目だけ28、以降は40)
    [Test]
    public void NotifyHit_多段ヒットのHPは1発目だけ軽減後の値で減る()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 3), _enemy, _state, _target);

        _state.NotifyHit();
        Assert.AreEqual(ReductionBattleFixture.Hp - FocusDamage, _target.CurrentHp.CurrentValue, "1発目");
        _state.NotifyHit();
        Assert.AreEqual(ReductionBattleFixture.Hp - FocusDamage - BaseDamage, _target.CurrentHp.CurrentValue, "2発目");
        _state.NotifyHit();
        Assert.AreEqual(ReductionBattleFixture.Hp - FocusDamage - BaseDamage * 2, _target.CurrentHp.CurrentValue, "3発目");
    }

    // 気合は2発目以降のヒットを待たず、1発目のヒットで外れる
    [Test]
    public void NotifyHit_多段ヒットでも気合は1発目で外れる()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 3), _enemy, _state, _target);

        _state.NotifyHit();

        Assert.IsFalse(_f.Has(_target, focus));
    }

    // 気合と反撃の構えを重ねた多段ヒットは、1発目が両方(27)・2発目以降が反撃の構えだけ(38)
    [Test]
    public void Execute_気合と反撃の構えを重ねた多段ヒットは1発目だけ両方が掛かる()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 3), _enemy, _state, _target);

        CollectionAssert.AreEqual(
            new[] { 27, CounterStanceDamage, CounterStanceDamage },
            Enumerable.Range(0, 3).Select(i => ReductionBattleFixture.DamageOf(request, i, _target)).ToArray());
    }

    // 気合と反撃の構えを重ねたとき、1発目のあとに残るのは反撃の構えだけ
    [Test]
    public void NotifyHit_気合と反撃の構えを重ねても外れるのは気合だけ()
    {
        var focus = _f.CreateFocus();
        var counterStance = _f.CreateCounterStance();
        _f.Manager.TryApply(_target.Id, focus, _target);
        _f.Manager.TryApply(_target.Id, counterStance, _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 2), _enemy, _state, _target);

        _state.NotifyHit();

        Assert.IsFalse(_f.Has(_target, focus), "気合は外れる");
        Assert.IsTrue(_f.Has(_target, counterStance), "反撃の構えは残る");
    }

    // ---- 技の途中で状態が変わっても、技を選んだ時点で決めた軽減は変わらない ----

    // 技を選んだあと、ヒットの前に気合が消されても、軽減されたヒットは軽減されたまま(HPは28減る)
    [Test]
    public void NotifyHit_技を選んだあとに気合が消されても決めた軽減は変わらない()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 2), _enemy, _state, _target);
        _f.Manager.TryRemoveEffect(_target.Id, focus);

        _state.NotifyHit();

        Assert.AreEqual(ReductionBattleFixture.Hp - FocusDamage, _target.CurrentHp.CurrentValue);
    }

    // 技を選んだあとに気合が消されたら、2発目以降は(元から軽減しないので)そのまま40のまま
    [Test]
    public void NotifyHit_技を選んだあとに気合が消されても2発目は軽減されない()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power, attackCount: 2), _enemy, _state, _target);
        _f.Manager.TryRemoveEffect(_target.Id, focus);

        _state.NotifyHit();
        _state.NotifyHit();

        Assert.AreEqual(ReductionBattleFixture.Hp - FocusDamage - BaseDamage, _target.CurrentHp.CurrentValue);
    }

    // ---- 全体攻撃 ----

    // 全体攻撃では、気合を持つ対象だけ最初のヒットが軽減され、持たない対象は軽減されない
    [Test]
    public void Execute_全体攻撃では気合を持つ対象だけ最初のヒットが軽減される()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.All, Power, attackCount: 2), _enemy, _state);

        Assert.AreEqual(FocusDamage, ReductionBattleFixture.DamageOf(request, 0, _target), "気合を持つ対象の1発目");
        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _other), "気合を持たない対象の1発目");
        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 1, _target), "気合を持つ対象の2発目");
    }

    // 全体攻撃では、気合を持つ全員がそれぞれ自分の最初の1ヒットで使う(全員の1発目が28、2発目が40)
    [Test]
    public void Execute_全体攻撃では当たった全員がそれぞれ最初のヒットで気合を使う()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _f.Manager.TryApply(_other.Id, _f.CreateFocus(), _other);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.All, Power, attackCount: 2), _enemy, _state);

        Assert.AreEqual(FocusDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
        Assert.AreEqual(FocusDamage, ReductionBattleFixture.DamageOf(request, 0, _other));
        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 1, _target));
        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 1, _other));
    }

    // 全体攻撃の最初のヒットで、気合を持つ全員の気合が外れる
    [Test]
    public void NotifyHit_全体攻撃の最初のヒットで全員の気合が外れる()
    {
        var focusA = _f.CreateFocus("気合A");
        var focusB = _f.CreateFocus("気合B");
        _f.Manager.TryApply(_target.Id, focusA, _target);
        _f.Manager.TryApply(_other.Id, focusB, _other);
        _f.Execute(_f.CreateAbility(AbilityTarget.All, Power, attackCount: 2), _enemy, _state);

        _state.NotifyHit();

        Assert.IsFalse(_f.Has(_target, focusA), "対象Aの気合");
        Assert.IsFalse(_f.Has(_other, focusB), "対象Bの気合");
    }

    // 全体攻撃に当たらなかった(生きていない)味方の気合は使われない
    [Test]
    public void NotifyHit_全体攻撃に当たらなかった味方の気合は残る()
    {
        var third = _f.Players[2];
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(third.Id, focus, third);
        third.SetCurrentHp(0);
        _f.Execute(_f.CreateAbility(AbilityTarget.All, Power), _enemy, _state);

        _state.NotifyHit();

        Assert.IsTrue(_f.Has(third, focus));
    }

    // ---- かばう ----

    // かばったときは、攻撃を受ける騎士の気合が使われる(かばわれた味方の気合は使われず残る)
    [Test]
    public void Execute_かばわれたときは攻撃を受ける騎士の気合が使われる()
    {
        var knight = _other;
        _f.Manager.TryApply(_target.Id, _f.CreateBuff("かばう", BuffCategory.Cover), knight);
        var knightFocus = _f.CreateFocus("騎士の気合");
        var coveredFocus = _f.CreateFocus("守られた味方の気合");
        _f.Manager.TryApply(knight.Id, knightFocus, knight);
        _f.Manager.TryApply(_target.Id, coveredFocus, _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);
        _state.NotifyHit();

        Assert.AreEqual(FocusDamage, ReductionBattleFixture.DamageOf(request, 0, knight), "騎士の気合で軽減される");
        Assert.IsFalse(_f.Has(knight, knightFocus), "騎士の気合は使われて外れる");
        Assert.IsTrue(_f.Has(_target, coveredFocus), "守られた味方の気合は使われず残る");
    }

    // かばったときに騎士が気合を持っていなければ、守られた味方が気合を持っていても軽減されない
    [Test]
    public void Execute_かばわれた味方だけが気合を持っていても軽減されない()
    {
        var knight = _other;
        _f.Manager.TryApply(_target.Id, _f.CreateBuff("かばう", BuffCategory.Cover), knight);
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, Power), _enemy, _state, _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, knight));
    }
}
