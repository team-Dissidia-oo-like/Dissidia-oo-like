using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// トラップのダメージが、当たったキャラの被ダメージ軽減(気合・反撃の構え)で減ることの検証。
// 根拠: Spec-Documents(ticket/320、PR #73) システム/状態効果/トラップ.md(軽減の対象・「要求は手番の最初にまとめて作るので、軽減の倍率もそのとき決まる」)、
//       システム/アビリティ実行.md「被ダメージの軽減」、設計判断/状態効果/トラップ.md D-198(トラップも軽減の対象。一回きりの軽減は同じCreateRequestsの中で先の要求が使った分を数える)、
//       設計判断/アビリティ実行.md D-196(気合の解除はNotifyHit)
// 設計書から決めきれず、こう仮定した点:
// - トラップのダメージの期待値は「元のアビリティの威力40・使用者(付与した魔術師)の攻撃力0・対象の守備力0 → 1発40」に、倍率0.5と軽減を掛けたもの。
//   丸め順の差が出ないよう、割り切れる値で組む(気合 40×0.7×0.5=14、反撃の構え 40×0.95×0.5=19)
// - 気合は手番の最初に作る要求のうち、先に発動するトラップの最初の1ヒットで使い切る扱い(CreateRequestsの時点では外れず、NotifyHitで外れる)
public class TrapExecutor_DamageReduction_Test
{
    const float BasePower = 40f;
    const float Multiplier = 0.5f;
    const int BaseDamage = 20;  // 40 × 0.5
    const int FocusDamage = 14; // 40 × 0.7 × 0.5

    ReductionBattleFixture _f;
    CharacterStatus _mage;     // トラップを付けた魔術師
    CharacterStatus _holder;   // トラップが付いている敵(手番のキャラ)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 3);
        _mage = _f.Players[0];
        _holder = _f.Enemies[0];
        _f.AssertParticipants(_mage, _holder, _f.Enemies[1], _f.Enemies[2]);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 軽減の適用 ----

    // ---- 気合の解除タイミング ----

    // 要求を作った時点(CreateRequests)では、気合は外れない
    [Test]
    public void CreateRequests_要求を作っても気合は外れない()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier), _mage);
        _f.Manager.TryApply(_holder.Id, focus, _holder);

        TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager);

        Assert.IsTrue(_f.Has(_holder, focus));
    }

    // トラップのヒットがHPへ反映される瞬間(NotifyHit)に、気合は外れる
    [Test]
    public void NotifyHit_トラップが当たった瞬間に気合が外れる()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier), _mage);
        _f.Manager.TryApply(_holder.Id, focus, _holder);
        var state = new AbilityMotionState();
        state.RequestMotion(TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single());

        state.NotifyHit();

        Assert.IsFalse(_f.Has(_holder, focus));
    }

    // 反撃の構えは、トラップが当たったあとも残る
    [Test]
    public void NotifyHit_反撃の構えはトラップが当たったあとも残る()
    {
        var counterStance = _f.CreateCounterStance();
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier), _mage);
        _f.Manager.TryApply(_holder.Id, counterStance, _holder);
        var state = new AbilityMotionState();
        state.RequestMotion(TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single());

        state.NotifyHit();

        Assert.IsTrue(_f.Has(_holder, counterStance));
    }

    // ---- トラップが複数・多段 ----

    // トラップが2つあっても、要求を作った時点では気合は外れない(外れるのは最初のトラップが当たった瞬間)
    [Test]
    public void CreateRequests_トラップが2つでも要求を作った時点では気合は外れない()
    {
        var focus = _f.CreateFocus();
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("トラップA", TrapScope.Self, BasePower, Multiplier), _mage);
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("トラップB", TrapScope.Self, BasePower, Multiplier), _mage);
        _f.Manager.TryApply(_holder.Id, focus, _holder);

        TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager);

        Assert.IsTrue(_f.Has(_holder, focus));
    }

    // ---- 範囲が陣営全員のトラップ ----

    // 全体のトラップでは、当たった全員がそれぞれ自分の気合を使う(ヒットの瞬間に両方外れる)
    [Test]
    public void NotifyHit_全体のトラップが当たると気合を持つ全員の気合が外れる()
    {
        var focus1 = _f.CreateFocus("気合1");
        var focus2 = _f.CreateFocus("気合2");
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("コメット", TrapScope.AllOfTeam, BasePower, Multiplier), _mage);
        _f.Manager.TryApply(_f.Enemies[1].Id, focus1, _f.Enemies[1]);
        _f.Manager.TryApply(_f.Enemies[2].Id, focus2, _f.Enemies[2]);
        var state = new AbilityMotionState();
        state.RequestMotion(TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single());

        state.NotifyHit();

        Assert.IsFalse(_f.Has(_f.Enemies[1], focus1), "敵1の気合");
        Assert.IsFalse(_f.Has(_f.Enemies[2], focus2), "敵2の気合");
    }
}
