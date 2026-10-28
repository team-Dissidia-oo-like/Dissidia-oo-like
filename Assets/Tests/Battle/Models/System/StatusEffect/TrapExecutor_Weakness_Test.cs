using System.Linq;
using NUnit.Framework;

// トラップのダメージは、弱点の表示も追加ターンも対象外: TrapExecutor が作る要求のヒットには、対象がその属性の弱点でも弱点の印を付けないことの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/アビリティ実行.md「属性弱点」(トラップのダメージは、弱点の表示も追加ターンも対象外)、
//       設計判断/アビリティ実行.md D-225(トラップのヒットには印を付けない)
// 仮定は AbilityExecutor_Weakness_Test の冒頭コメントを参照。
public class TrapExecutor_Weakness_Test
{
    ReductionBattleFixture _f;
    CharacterStatus _bearer;  // トラップが付いた味方(火の弱点を持つ)
    CharacterStatus _mage;    // トラップを付けた敵

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _bearer = _f.Players[0];
        _mage = _f.Enemies[0];
        _f.AssertParticipants(_bearer, _mage);
        _mage.Attack = 20f;
        WeaknessTestHelper.SetResistance(_bearer, AttributeType.Fire, -0.5f);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 手番の最初に発動するトラップが火属性で、持ち主が火の弱点でも、要求のヒットに弱点の印は付かない
    [Test]
    public void CreateRequests_火属性のトラップでも持ち主が弱点でも印は付かない()
    {
        var trap = _f.CreateTrap("火のトラップ", TrapScope.Self, basePower: 10f, powerMultiplier: 1f, attribute: AttributeType.Fire);
        Assert.IsTrue(_f.Manager.TryApply(_bearer.Id, trap, _mage), "前提: トラップが付く");

        var request = TrapExecutor.CreateRequests(_bearer, _f.Characters, _f.Manager).Single();

        Assert.IsNotEmpty(request.Hits, "前提: トラップのヒットがあるはず");
        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness));
    }

    // 全体(AllOfTeam)のトラップでも、持ち主のチームの弱点のキャラに印は付かない
    [Test]
    public void CreateRequests_全体のトラップでも印は付かない()
    {
        var trap = _f.CreateTrap("火の全体トラップ", TrapScope.AllOfTeam, basePower: 10f, powerMultiplier: 1f, attribute: AttributeType.Fire);
        Assert.IsTrue(_f.Manager.TryApply(_bearer.Id, trap, _mage), "前提: トラップが付く");

        var request = TrapExecutor.CreateRequests(_bearer, _f.Characters, _f.Manager).Single();

        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness));
    }
}
