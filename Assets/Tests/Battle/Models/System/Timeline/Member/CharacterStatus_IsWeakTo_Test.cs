using System.Collections.Generic;
using NUnit.Framework;

// 弱点の判定 CharacterStatus.IsWeakTo(AttributeType) の検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/アビリティ実行.md「属性弱点」(耐性が0未満の属性を弱点とする。0は弱点ではない。無属性は耐性の値によらず弱点にならない)、
//       設計判断/アビリティ実行.md D-224(IsWeakTo が弱点の唯一の定義。許容誤差は持たず、耐性を書き込む側が小数第4位で丸める)
// 設計書から決めきれず、こう仮定した点:
// - IsWeakTo は CharacterStatus の public な bool を返すメソッドで、引数は AttributeType 1つ
// - 「書き込み側が丸める」の確認には、実在する書き込み側(聖なる護り。耐性を ±0.1 する)を使う
public class CharacterStatus_IsWeakTo_Test
{
    ReductionBattleFixture _f;
    CharacterStatus _character;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _character = _f.Players[0];
        _f.AssertParticipants(_character);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 負の値・0・正の値 ----

    // 耐性が0未満の属性は弱点(境界の-0.0001、通常の-0.5、-1)
    [TestCase(-0.0001f)]
    [TestCase(-0.5f)]
    [TestCase(-1f)]
    public void IsWeakTo_耐性が負なら弱点(float resistance)
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.Fire, resistance);

        Assert.IsTrue(_character.IsWeakTo(AttributeType.Fire));
    }

    // 耐性がちょうど0の属性は弱点ではない(境界)
    [Test]
    public void IsWeakTo_耐性がちょうど0なら弱点ではない()
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.Fire, 0f);

        Assert.IsFalse(_character.IsWeakTo(AttributeType.Fire));
    }

    // 耐性が正の属性は弱点ではない
    [TestCase(0.0001f)]
    [TestCase(0.5f)]
    [TestCase(1f)]
    public void IsWeakTo_耐性が正なら弱点ではない(float resistance)
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.Fire, resistance);

        Assert.IsFalse(_character.IsWeakTo(AttributeType.Fire));
    }

    // 耐性のエントリが無い(未設定=耐性0扱い)属性は弱点ではない
    [Test]
    public void IsWeakTo_耐性が未設定の属性は弱点ではない()
    {
        Assert.IsEmpty(_character.AttributeResistance, "前提: 耐性が未設定");

        foreach (var attribute in AllAttributes())
        {
            Assert.IsFalse(_character.IsWeakTo(attribute), attribute.ToString());
        }
    }

    // 許容誤差は持たない: ごく小さな負の値でも弱点になる(誤差は書き込み側で消す。D-224)
    [Test]
    public void IsWeakTo_ごく小さな負の値でも許容誤差なしで弱点になる()
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.Fire, -0.000001f);

        Assert.IsTrue(_character.IsWeakTo(AttributeType.Fire));
    }

    // ---- 属性ごとの独立 ----

    // ある属性が弱点でも、別の属性は弱点にならない
    [Test]
    public void IsWeakTo_弱点なのは耐性が負の属性だけ()
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.Fire, -0.5f);
        WeaknessTestHelper.SetResistance(_character, AttributeType.Water, 0.5f);

        Assert.IsTrue(_character.IsWeakTo(AttributeType.Fire));
        Assert.IsFalse(_character.IsWeakTo(AttributeType.Water));
        Assert.IsFalse(_character.IsWeakTo(AttributeType.Thunder));
    }

    // 7属性それぞれについて、その属性の耐性が負なら、その属性だけが弱点になる
    [TestCase(AttributeType.Fire)]
    [TestCase(AttributeType.Water)]
    [TestCase(AttributeType.Thunder)]
    [TestCase(AttributeType.Wind)]
    [TestCase(AttributeType.Earth)]
    [TestCase(AttributeType.Light)]
    [TestCase(AttributeType.Dark)]
    public void IsWeakTo_属性ごとに自分の耐性だけを見る(AttributeType weakAttribute)
    {
        WeaknessTestHelper.SetResistance(_character, weakAttribute, -0.5f);

        foreach (var attribute in AllAttributes())
        {
            Assert.AreEqual(attribute == weakAttribute, _character.IsWeakTo(attribute), attribute.ToString());
        }
    }

    // 攻撃タイプの耐性が負でも、属性の弱点にはならない
    [Test]
    public void IsWeakTo_攻撃タイプの耐性は見ない()
    {
        _character.AttackTypeResistance = new List<AttackTypeResistanceEntry>
        {
            new AttackTypeResistanceEntry { Type = AttackType.Melee, Value = -0.5f },
        };

        foreach (var attribute in AllAttributes())
        {
            Assert.IsFalse(_character.IsWeakTo(attribute), attribute.ToString());
        }
    }

    // ---- 無属性 ----

    // 無属性は、無属性の耐性エントリが負でも弱点にならない
    [TestCase(-0.0001f)]
    [TestCase(-0.5f)]
    [TestCase(-1f)]
    public void IsWeakTo_無属性は耐性が負でも弱点にならない(float resistance)
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.None, resistance);

        Assert.IsFalse(_character.IsWeakTo(AttributeType.None));
    }

    // 無属性のエントリが負でも、ほかの属性の判定には影響しない
    [Test]
    public void IsWeakTo_無属性の耐性はほかの属性の判定に影響しない()
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.None, -0.5f);

        foreach (var attribute in AllAttributes())
        {
            Assert.IsFalse(_character.IsWeakTo(attribute), attribute.ToString());
        }
    }

    // ---- 丸め(書き込み側) ----

    // 火耐性-0.1のキャラに聖なる護り(+0.1)を付けると、耐性は誤差なしの0になり、弱点でなくなる(0.1の足し算の誤差で極小の負が残ると弱点と判定されてしまう)
    [Test]
    public void IsWeakTo_聖なる護りで耐性が0に戻ったら誤差が残らず弱点でなくなる()
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.Fire, -0.1f);
        Assert.IsTrue(_character.IsWeakTo(AttributeType.Fire), "前提: 付与前は火の弱点");

        Assert.IsTrue(_f.Manager.TryApply(_character.Id, _f.CreateHolyProtection(), _character), "前提: 聖なる護りが付く");

        Assert.AreEqual(0f, _character.GetAttributeResistance(AttributeType.Fire), "丸めて誤差を残さないはず");
        Assert.IsFalse(_character.IsWeakTo(AttributeType.Fire));
    }

    // 聖なる護りを付けたまま、解除で戻した火耐性-0.1も、誤差なしで元の弱点のまま(解除側の丸め)
    [Test]
    public void IsWeakTo_聖なる護りの解除で耐性が元に戻り弱点のまま()
    {
        WeaknessTestHelper.SetResistance(_character, AttributeType.Fire, -0.1f);
        var protection = _f.CreateHolyProtection();
        Assert.IsTrue(_f.Manager.TryApply(_character.Id, protection, _character), "前提: 聖なる護りが付く");
        var active = _f.Manager.GetActiveEffects(_character.Id)[0];

        _f.Manager.Remove(_character.Id, active);

        Assert.AreEqual(-0.1f, _character.GetAttributeResistance(AttributeType.Fire), 0.00001f);
        Assert.IsTrue(_character.IsWeakTo(AttributeType.Fire));
    }

    static IEnumerable<AttributeType> AllAttributes() => (AttributeType[])System.Enum.GetValues(typeof(AttributeType));
}
