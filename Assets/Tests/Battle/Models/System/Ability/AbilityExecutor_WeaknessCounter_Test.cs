using System.Linq;
using NUnit.Framework;

// 反撃は弱点を突かない: AbilityExecutor.ExecuteCounter が作る反撃のヒットには、攻撃者の耐性が負でも弱点の印を付けないことの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/アビリティ実行.md「反撃（カウンター）」の「反撃の中身」(無属性なので弱点は突かず、追加ターンにもならない)、
//       設計判断/アビリティ実行.md D-224(無属性は耐性の値によらず弱点にならない)
// 仮定は CounterBattleFixture と AbilityExecutor_Weakness_Test の冒頭コメントを参照。
public class AbilityExecutor_WeaknessCounter_Test
{
    CounterBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _knight;  // 反撃する味方
    CharacterStatus _enemy;   // 攻撃者(反撃を受ける側)

    [SetUp]
    public void SetUp()
    {
        _f = CounterBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _state = new AbilityMotionState();
        _knight = _f.Players[0];
        _enemy = _f.Enemies[0];
        _f.Inner.AssertParticipants(_knight, _enemy);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 攻撃者の全属性(無属性を含む)の耐性が負でも、反撃のヒットに弱点の印は付かない(反撃は無属性で、無属性は弱点を突かない)
    [Test]
    public void ExecuteCounter_攻撃者の耐性が負でも弱点の印は付かない()
    {
        WeaknessTestHelper.SetAllResistances(_enemy, -0.5f);

        var request = _f.ExecuteCounter(_f.Assets.CreateCounterAbility(), _knight, _enemy, _state);

        Assert.IsNotEmpty(request.Hits, "前提: 反撃のヒットがあるはず");
        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness));
    }

    // 反撃のヒットを反映しても、AbilityMotionState の HasHitWeakness は立たない(反撃で追加ターンを得ない)
    [Test]
    public void ExecuteCounter_反撃のヒットでHasHitWeaknessは立たない()
    {
        WeaknessTestHelper.SetAllResistances(_enemy, -0.5f);
        _f.ExecuteCounter(_f.Assets.CreateCounterAbility(), _knight, _enemy, _state);

        _state.NotifyHit();

        Assert.IsFalse(_state.HasHitWeakness);
    }
}
