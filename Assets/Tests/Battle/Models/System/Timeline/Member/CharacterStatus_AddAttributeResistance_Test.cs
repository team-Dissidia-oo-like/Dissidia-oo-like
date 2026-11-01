using System.Collections.Generic;
using NUnit.Framework;

// 属性耐性の共通の書き込み CharacterStatus.AddAttributeResistance の検証(聖なる護り・属性耐性ダウン・憑依斬のデバフが共有する)。
// 根拠: Spec-Documents 設計判断/状態効果/個別効果.md D-246(耐性の書き込みは CharacterStatus.AddAttributeResistance を使う。D-195 の形のまま共有する)、
//       D-195(属性ごとのエントリを加減算し、該当属性のエントリが無ければ追加する)、
//       同ファイル「ゲートで落とした候補」(耐性を書き込むときに小数第4位で丸める)、
//       設計判断/アビリティ実行.md D-224(弱点の判定は許容誤差を持たず、書き込む側が丸めて誤差を残さない)
// 設計書から決めきれず、こう仮定した点:
// - シグネチャは public void AddAttributeResistance(AttributeType type, float delta)(delta を足す。下げるときは負の値を渡す)
public class CharacterStatus_AddAttributeResistance_Test
{
    CharacterStatus _character;

    [SetUp]
    public void SetUp()
    {
        _character = new CharacterStatus("id", "キャラ", null, CharacterTeam.Enemy, speed: 10f, attack: 0f, defense: 0f, maxHp: 100);
        _character.AttributeResistance = new List<AttributeTypeResistanceEntry>();
    }

    // エントリが無い属性に足すと、その値のエントリが追加される(0 - 0.125 = -0.125)
    [Test]
    public void AddAttributeResistance_エントリが無ければ追加される()
    {
        _character.AddAttributeResistance(AttributeType.Water, -0.125f);

        Assert.AreEqual(-0.125f, _character.GetAttributeResistance(AttributeType.Water));
    }

    // エントリが無い属性に足しても、エントリは1つだけ追加される(同じ属性が重複しない)
    [Test]
    public void AddAttributeResistance_同じ属性に2回足してもエントリは1つ()
    {
        _character.AddAttributeResistance(AttributeType.Water, -0.125f);
        _character.AddAttributeResistance(AttributeType.Water, -0.125f);

        Assert.AreEqual(1, _character.AttributeResistance.FindAll(e => e.Type == AttributeType.Water).Count);
    }

    // 既にエントリがある属性には加算される(0.5 - 0.25 = 0.25)
    [Test]
    public void AddAttributeResistance_既存のエントリに加算される()
    {
        _character.AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = AttributeType.Wind, Value = 0.5f });

        _character.AddAttributeResistance(AttributeType.Wind, -0.25f);

        Assert.AreEqual(0.25f, _character.GetAttributeResistance(AttributeType.Wind));
    }

    // 他の属性のエントリは変わらない
    [Test]
    public void AddAttributeResistance_他の属性は変わらない()
    {
        _character.AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.3f });

        _character.AddAttributeResistance(AttributeType.Water, -0.125f);

        Assert.AreEqual(0.3f, _character.GetAttributeResistance(AttributeType.Fire), "火");
        Assert.AreEqual(0f, _character.GetAttributeResistance(AttributeType.Wind), "風");
    }

    // 足して引くと、浮動小数点の誤差が残らず元の値にきっちり戻る(小数第4位で丸めて書く)。
    // 0.2f・0.45f・0.05f は 0.1f を素のfloat計算で足して引くと元に戻らない値
    [TestCase(0.2f)]
    [TestCase(0.45f)]
    [TestCase(0.05f)]
    public void AddAttributeResistance_足して引くと元の値にきっちり戻る(float original)
    {
        _character.AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = original });

        _character.AddAttributeResistance(AttributeType.Fire, 0.1f);
        _character.AddAttributeResistance(AttributeType.Fire, -0.1f);

        Assert.AreEqual(original, _character.GetAttributeResistance(AttributeType.Fire));
    }

    // 0から下げて戻すと、きっちり0に戻り弱点ではなくなる(極小の負の値が残らない)
    [TestCase(0.125f)]
    [TestCase(0.25f)]
    [TestCase(0.1f)]
    public void AddAttributeResistance_0から下げて戻すと弱点でなくなる(float amount)
    {
        _character.AddAttributeResistance(AttributeType.Water, -amount);
        _character.AddAttributeResistance(AttributeType.Water, amount);

        Assert.IsFalse(_character.IsWeakTo(AttributeType.Water));
    }
}
