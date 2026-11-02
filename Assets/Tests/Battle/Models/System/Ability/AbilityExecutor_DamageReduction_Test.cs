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

    // ---- 多段ヒット ----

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

    // ---- 全体攻撃 ----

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

}
