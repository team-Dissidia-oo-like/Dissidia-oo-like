using NUnit.Framework;
using UnityEngine;

// 敵AIの「倒せる」判定の予測ダメージにクリティカルを含めないことの検証。
// 根拠: Spec-Documents(ticket/329、PR #77) システム/アビリティ実行.md「クリティカル」(敵AIの「倒せる」判定の予測ダメージには、クリティカルを含めない)、
//       システム/敵AI/発動条件.md(予測ダメージにクリティカルは含めない)、設計判断/アビリティ実行.md D-217(PredictDamagePerHit は「クリティカルではない」で式を通す)
// 設計書から決めきれず、こう仮定した点:
// - PredictDamagePerHit / PredictTotalDamage のシグネチャは従来のまま(予測は乱数を引かないので乱数源を受け取らない)
// 共通の数値: 使用者(敵)の攻撃力20・威力20・対象の守備力0 → クリティカルでない1発は40、クリティカルなら60
public class AbilityExecutor_PredictCritical_Test
{
    CriticalBattleFixture _f;
    CharacterStatus _enemy;   // 予測する側(使用者)
    CharacterStatus _target;  // 味方0(バフが付いていない)

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _enemy = _f.Enemies[0];
        _target = _f.Players[0];
        _enemy.Attack = CriticalBattleFixture.UserAttack;
        // 使用者に、いつでも効く率100%と、バフの無い相手に効く天性の銃使いの両方を付けても、予測は変わらない
        _f.Give(_enemy, _f.CreateCriticalRateBuff("率100", 1f, onlyWhenTargetHasNoBuffs: false));
        _f.Give(_enemy, _f.CreateTenseiGunner());
        _f.Base.AssertParticipants(_enemy, _target, _f.Players[1]);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 使用者のクリティカル率が100%でも、予測の1発はクリティカルを含めない通常の40
    [Test]
    public void PredictDamagePerHit_クリティカルを含めない()
    {
        var ability = _f.CreateSingleAbility();

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());

        Assert.AreEqual(CriticalBattleFixture.NormalDamage, predicted);
    }

    // 全ヒットの合計の予測もクリティカルを含めない(3ヒットで 40 × 3 = 120。クリティカル込みの 180 ではない)
    [Test]
    public void PredictTotalDamage_クリティカルを含めない()
    {
        var ability = _f.CreateSingleAbility(attackCount: 3);

        var predicted = AbilityExecutor.PredictTotalDamage(ability, _enemy, _target, CreateContext());

        Assert.AreEqual(120, predicted);
    }

    // 予測は乱数を引かない(予測のたびに乱数列が進むと、判定の結果がずれるため)。引くと想定外の乱数の引きで失敗する
    [Test]
    public void Predict_乱数を引かない()
    {
        var ability = _f.CreateSingleAbility(attackCount: 3);
        var context = CreateContext();

        AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, context);
        AbilityExecutor.PredictTotalDamage(ability, _enemy, _target, context);

        Assert.IsEmpty(_f.Random.Calls);
    }

    // 「倒せる」は、クリティカルが出なくても倒せるときだけ成立する: HP130の相手に3ヒット(通常120・クリティカル込み180)は、倒せないと見なされる
    [Test]
    public void CanDefeat_クリティカルが出れば倒せる程度のHPでは成立しない()
    {
        _target.SetCurrentHp(130);

        Assert.IsFalse(IsCanDefeatSatisfied(attackCount: 3));
    }

    // HP120の相手に3ヒット(通常120)は、クリティカルに頼らず倒せるので成立する
    [Test]
    public void CanDefeat_クリティカルが出なくても倒せるHPなら成立する()
    {
        _target.SetCurrentHp(120);

        Assert.IsTrue(IsCanDefeatSatisfied(attackCount: 3));
    }

    // 予測は実際の通常の1発と一致する(判定が通らなかったときのヒットと同じ値)
    [Test]
    public void PredictDamagePerHit_クリティカルが出なかった実際の1発と一致する()
    {
        var ability = _f.CreateSingleAbility();
        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, CreateContext());
        // 率を上げるバフを外した使用者で撃つと、クリティカルの出ない通常の1発になる
        foreach (var effect in System.Linq.Enumerable.ToList(_f.Manager.GetActiveEffects(_enemy.Id)))
        {
            _f.Manager.Remove(_enemy.Id, effect);
        }
        var request = _f.Execute(ability, _enemy, new AbilityMotionState(), _target);

        Assert.AreEqual(CriticalBattleFixture.HitOf(request, 0, _target).Damage, predicted);
    }

    // ---- helpers ----

    IAbilityContext CreateContext() => new AbilityContext(_enemy, _f.Characters, _f.Manager, _f.Base.SpecialParameterManager);

    // 敵(使用者)が威力20・指定の攻撃回数のアビリティで、生きている相手(味方0)を倒せるか
    bool IsCanDefeatSatisfied(int attackCount)
    {
        var ability = _f.Base.CreateAbility(AbilityTarget.Single, CriticalBattleFixture.Power, attackCount);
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
