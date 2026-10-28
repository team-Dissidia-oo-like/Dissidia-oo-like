using System.Linq;
using NUnit.Framework;

// トラップはクリティカルの対象にならないことの検証。
// 根拠: Spec-Documents(ticket/329、PR #77) システム/アビリティ実行.md「クリティカル」(トラップはクリティカルしない)、
//       設計判断/アビリティ実行.md D-220(トラップ TrapExecutor は判定せず、常にクリティカル無しで計算する。トラップは付与したキャラが倒れていても発動する=D-160)
// 設計書から決めきれず、こう仮定した点:
// - TrapExecutor.CreateRequests のシグネチャは従来のまま(トラップは判定しないので乱数源を受け取らない)
// - トラップのダメージの期待値は「元のアビリティの威力40・付与した魔術師の攻撃力0・対象の守備力0 → 1発40」に倍率0.5を掛けた20
public class TrapExecutor_Critical_Test
{
    const float BasePower = 40f;
    const float Multiplier = 0.5f;
    const int ExpectedDamage = 20; // 40 × 0.5

    CriticalBattleFixture _f;
    CharacterStatus _mage;    // トラップを付けた魔術師(クリティカル率100%のバフを持つ)
    CharacterStatus _holder;  // トラップが付いている敵(手番のキャラ)

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 1, enemyCount: 3);
        _mage = _f.Players[0];
        _holder = _f.Enemies[0];
        _f.Give(_mage, _f.CreateCriticalRateBuff("率100", 1f, onlyWhenTargetHasNoBuffs: false));
        _f.Base.AssertParticipants(_mage, _holder, _f.Enemies[1], _f.Enemies[2]);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 付与した魔術師のクリティカル率が100%でも、トラップのダメージは1.5倍にならず、IsCriticalも立たない(Selfのトラップ)
    [Test]
    public void CreateRequests_付与者の率が100パーセントでもトラップはクリティカルしない()
    {
        _f.Manager.TryApply(_holder.Id, _f.Base.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier), _mage);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        var hit = CriticalBattleFixture.HitOf(request, 0, _holder);
        Assert.AreEqual(ExpectedDamage, hit.Damage);
        Assert.IsFalse(hit.IsCritical);
    }

    // 陣営全体に当たるトラップ(複数ヒット)でも、どのヒットのどの対象もクリティカルしない
    [Test]
    public void CreateRequests_全体のトラップの全ヒットがクリティカルしない()
    {
        _f.Manager.TryApply(_holder.Id, _f.Base.CreateTrap("トラップ", TrapScope.AllOfTeam, BasePower, Multiplier, attackCount: 2), _mage);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        var all = request.Hits.SelectMany(h => h.TargetDamages).ToList();
        Assert.AreEqual(2 * 3, all.Count, "前提: 2ヒット × 敵3体");
        Assert.IsTrue(all.All(d => d.Damage == ExpectedDamage && !d.IsCritical));
    }

    // 天性の銃使い(バフの無い敵に+40%)を持つ魔術師のトラップでも、バフの無い敵にクリティカルしない
    [Test]
    public void CreateRequests_天性の銃使いを持つ付与者のトラップもクリティカルしない()
    {
        _f.Give(_mage, _f.CreateTenseiGunner());
        _f.Manager.TryApply(_holder.Id, _f.Base.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier), _mage);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _holder).IsCritical);
        Assert.AreEqual(ExpectedDamage, CriticalBattleFixture.HitOf(request, 0, _holder).Damage);
    }

    // トラップが当たったとき、HPも非クリティカルの値だけ減る
    [Test]
    public void NotifyHit_トラップのHPは非クリティカルの値だけ減る()
    {
        _f.Manager.TryApply(_holder.Id, _f.Base.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier), _mage);
        var state = new AbilityMotionState();
        state.RequestMotion(TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single());

        state.NotifyHit();

        Assert.AreEqual(ReductionBattleFixture.Hp - ExpectedDamage, _holder.CurrentHp.CurrentValue);
    }
}
