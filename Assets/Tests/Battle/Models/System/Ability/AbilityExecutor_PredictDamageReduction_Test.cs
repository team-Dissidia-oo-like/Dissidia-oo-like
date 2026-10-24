using NUnit.Framework;
using UnityEngine;

// 敵AIの「倒せる」判定の予測ダメージが、対象が今持っている被ダメージ軽減を含むことの検証。
// 根拠: Spec-Documents(ticket/320、PR #73) システム/アビリティ実行.md「被ダメージの軽減」
//       (「敵AIの『倒せる』判定の予測ダメージにも、対象が今持っている軽減を含める(一回きりの軽減は最初の1ヒットだけ)。予測と実際がずれないようにするため」)、
//       設計判断/アビリティ実行.md D-196(予測 PredictDamagePerHit も同じ式を通す)
// 設計書から決めきれず、こう仮定した点:
// - PredictDamagePerHit のシグネチャは従来のまま
//   public static int PredictDamagePerHit(AbilityDataAsset ability, CharacterStatus user, CharacterStatus target, IAbilityContext context)
//   (対象の軽減は、渡された AbilityContext(StatusEffectManager を持つ)経由で引ける想定。引数が増えるなら、この呼び出しを合わせる)
// - 一回きりの軽減が「最初の1ヒットだけ」であることは、PredictDamagePerHit(1発分)ではなく、攻撃回数を掛けて現在HPと比べる
//   CanDefeatConditionDataAsset.IsSatisfied の結果で検証する(1発分の値が最初のヒットの値か平常時の値かは設計書から決められないため)
// - 予測は軽減の効果を消費しない(予測のたびに気合が外れない)
// 共通の数値: 使用者(敵)の攻撃力20・威力20・対象の守備力0 → 軽減なしの1発は40
public class AbilityExecutor_PredictDamageReduction_Test
{
    ReductionBattleFixture _f;
    CharacterStatus _enemy;  // 予測する側(使用者)
    CharacterStatus _target; // 軽減を持つ側

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _enemy = _f.Enemies[0];
        _target = _f.Players[0];
        _enemy.Attack = 20f;
        _f.AssertParticipants(_enemy, _target);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- PredictDamagePerHit ----

    // 反撃の構え(常に5%軽減)を持つ対象への予測は、軽減後の1発(38)
    [Test]
    public void PredictDamagePerHit_反撃の構えを含める()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);
        var ability = _f.CreateAbility(AbilityTarget.Single, 20f);

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());

        Assert.AreEqual(38, predicted);
    }

    // 反撃の構えの予測は、実際にExecuteしたときの1発のダメージと一致する(予測と実際がずれない)
    [Test]
    public void PredictDamagePerHit_反撃の構えの予測は実際のダメージと一致する()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);
        var ability = _f.CreateAbility(AbilityTarget.Single, 20f);
        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());

        var request = _f.Execute(ability, _enemy, new AbilityMotionState(), _target);

        Assert.AreEqual(ReductionBattleFixture.DamageOf(request, 0, _target), predicted);
    }

    // 軽減が無い対象への予測は、従来どおり(40)
    [Test]
    public void PredictDamagePerHit_軽減が無ければ従来どおり()
    {
        var ability = _f.CreateAbility(AbilityTarget.Single, 20f);

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());

        Assert.AreEqual(40, predicted);
    }

    // 予測は気合を消費しない(予測しただけでは、付いたまま)
    [Test]
    public void PredictDamagePerHit_気合を外さない()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);
        var ability = _f.CreateAbility(AbilityTarget.Single, 20f);

        AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());
        AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());

        Assert.IsTrue(_f.Has(_target, focus));
    }

    // 気合を予測のために何度か呼んだあとでも、実際の攻撃では気合が1回分きちんと効く(28)
    [Test]
    public void PredictDamagePerHit_予測を呼んだあとも実際の攻撃では気合が効く()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        var ability = _f.CreateAbility(AbilityTarget.Single, 20f);
        AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());

        var request = _f.Execute(ability, _enemy, new AbilityMotionState(), _target);

        Assert.AreEqual(28, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // ---- 「倒せる」判定(CanDefeatConditionDataAsset) ----

    // 軽減が無ければ、1発40で現在HP40の対象を倒せる(基準)
    [Test]
    public void CanDefeat_軽減が無ければ倒せる()
    {
        _target.SetCurrentHp(40);

        Assert.IsTrue(IsCanDefeatSatisfied(attackCount: 1));
    }

    // 気合を持つ対象は、1発40のはずが28に減るので、現在HP40では倒せない
    [Test]
    public void CanDefeat_気合を持つ対象は倒せないと判定される()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _target.SetCurrentHp(40);

        Assert.IsFalse(IsCanDefeatSatisfied(attackCount: 1));
    }

    // 気合を持つ対象でも、現在HPが軽減後の値(28)ちょうどなら倒せる(境界)
    [Test]
    public void CanDefeat_気合を持つ対象は現在HPが軽減後の値ちょうどなら倒せる()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _target.SetCurrentHp(28);

        Assert.IsTrue(IsCanDefeatSatisfied(attackCount: 1));
    }

    // 反撃の構え(38)でも、現在HP40では倒せない
    [Test]
    public void CanDefeat_反撃の構えを持つ対象は倒せないと判定される()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);
        _target.SetCurrentHp(40);

        Assert.IsFalse(IsCanDefeatSatisfied(attackCount: 1));
    }

    // 反撃の構えを持つ対象でも、現在HPが軽減後の値(38)ちょうどなら倒せる(境界)
    [Test]
    public void CanDefeat_反撃の構えを持つ対象は現在HPが軽減後の値ちょうどなら倒せる()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);
        _target.SetCurrentHp(38);

        Assert.IsTrue(IsCanDefeatSatisfied(attackCount: 1));
    }

    // 2回攻撃で現在HP70: 軽減が無ければ40×2=80で倒せる(基準)
    [Test]
    public void CanDefeat_2回攻撃で軽減が無ければ倒せる()
    {
        _target.SetCurrentHp(70);

        Assert.IsTrue(IsCanDefeatSatisfied(attackCount: 2));
    }

    // 2回攻撃で現在HP70: 気合は最初の1ヒットだけ軽減する(28+40=68)ので倒せない。
    // 全ヒットが軽減される(28×2=56)としても倒せないので、この判定で区別できるのは「軽減を含める」ことまで
    [Test]
    public void CanDefeat_2回攻撃で気合を持つ対象は倒せないと判定される()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _target.SetCurrentHp(70);

        Assert.IsFalse(IsCanDefeatSatisfied(attackCount: 2));
    }

    // 2回攻撃で現在HP68: 気合は最初の1ヒットだけ軽減する(28+40=68)ので、ちょうど倒せる。
    // 全ヒットが軽減される(56)と誤っていれば倒せないと出るため、「最初の1ヒットだけ」の境界を区別できる
    [Test]
    public void CanDefeat_2回攻撃で気合は最初の1ヒットだけ軽減して予測する()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateFocus(), _target);
        _target.SetCurrentHp(68);

        Assert.IsTrue(IsCanDefeatSatisfied(attackCount: 2));
    }

    // 判定のために呼んでも、気合は外れない
    [Test]
    public void CanDefeat_判定しても気合は外れない()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_target.Id, focus, _target);
        _target.SetCurrentHp(40);

        IsCanDefeatSatisfied(attackCount: 1);

        Assert.IsTrue(_f.Has(_target, focus));
    }

    // ---- helpers ----

    IAbilityContext CreateContext() => new AbilityContext(_enemy, _f.Characters, _f.Manager, _f.SpecialParameterManager);

    // 敵(使用者)が威力20・指定の攻撃回数のアビリティで、生きている相手(味方0)を倒せるか
    bool IsCanDefeatSatisfied(int attackCount)
    {
        var ability = _f.CreateAbility(AbilityTarget.Single, 20f, attackCount);
        var condition = ScriptableObject.CreateInstance<CanDefeatConditionDataAsset>();
        try
        {
            var aliveOpponents = new System.Collections.Generic.List<CharacterStatus> { _target };
            return condition.IsSatisfied(new AbilityActivationContext(_enemy, ability, aliveOpponents, CreateContext()));
        }
        finally
        {
            Object.DestroyImmediate(condition);
        }
    }
}
