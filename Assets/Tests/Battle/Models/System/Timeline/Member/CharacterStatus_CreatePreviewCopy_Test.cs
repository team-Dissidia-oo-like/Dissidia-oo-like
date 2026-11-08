using System.Collections.Generic;
using NUnit.Framework;

// 予測用の対象の写し(CharacterStatus.CreatePreviewCopy)が、ダメージの式が読む値を写し、元と独立していることの検証(ticket-395)。
// 根拠: Spec-Documents システム/アビリティ実行.md 登場クラス CharacterStatus(ダメージの式が読む値(チーム・攻撃力・素の攻撃力・守備力・HP・耐性)だけを写した別のインスタンス)・
//       気をつける点(式が読む値を全部写す。足し忘れると予測だけ初期値で計算し、実際とずれる)、設計判断/アビリティ実行.md D-269(本物の状態は変えない)
// 設計書から決めきれず、こう仮定した点:
// - シグネチャは public CharacterStatus CreatePreviewCopy()(引数なしのインスタンスメソッド)
// - 「耐性」は、ダメージの式が読む属性耐性(AttributeResistance)と攻撃タイプ耐性(AttackTypeResistance)の両方
// - 「HP」は現在HP(CurrentHp)。最大HP・Id・名前・速度・HPストッパーなど、式が読まない値を写すかは検証しない
public class CharacterStatus_CreatePreviewCopy_Test
{
    CharacterStatus _original;

    [SetUp]
    public void SetUp()
    {
        // 素の攻撃力は30。バフ・デバフを受けた後を想定して、攻撃力・守備力・HP・耐性を初期値から変えておく
        _original = new CharacterStatus("p0", "味方0", null, CharacterTeam.Player, 10f, 30f, 40f, 500);
        _original.Attack = 45f;
        _original.Defense = 25f;
        _original.SetCurrentHp(321);
        _original.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new() { Type = AttributeType.Water, Value = -0.125f },
            new() { Type = AttributeType.Fire, Value = 0.5f },
        };
        _original.AttackTypeResistance = new List<AttackTypeResistanceEntry>
        {
            new() { Type = AttackType.Melee, Value = 0.25f },
        };
    }

    // ---- 写す値 ----

    // 写しは元とは別のインスタンス
    [Test]
    public void CreatePreviewCopy_元とは別のインスタンスを返す()
    {
        Assert.AreNotSame(_original, _original.CreatePreviewCopy());
    }

    // チームを写す
    [Test]
    public void CreatePreviewCopy_チームを写す()
    {
        Assert.AreEqual(_original.Team, _original.CreatePreviewCopy().Team);
    }

    // 今の攻撃力(バフ・デバフで変わった後の値)を写す
    [Test]
    public void CreatePreviewCopy_今の攻撃力を写す()
    {
        Assert.AreEqual(_original.Attack, _original.CreatePreviewCopy().Attack);
    }

    // 素の攻撃力を、今の攻撃力とは別に写す(攻撃力の比が元と同じになる)
    [Test]
    public void CreatePreviewCopy_素の攻撃力を今の攻撃力とは別に写す()
    {
        Assert.AreNotEqual(_original.Attack, _original.BaseAttack, "前提: 今の攻撃力と素の攻撃力が違うはず");

        Assert.AreEqual(_original.BaseAttack, _original.CreatePreviewCopy().BaseAttack);
    }

    // 守備力を写す
    [Test]
    public void CreatePreviewCopy_守備力を写す()
    {
        Assert.AreEqual(_original.Defense, _original.CreatePreviewCopy().Defense);
    }

    // 現在HPを写す
    [Test]
    public void CreatePreviewCopy_現在HPを写す()
    {
        Assert.AreEqual(_original.CurrentHp.CurrentValue, _original.CreatePreviewCopy().CurrentHp.CurrentValue);
    }

    // 属性耐性を属性ごとに写す(負の耐性=弱点も含む)
    [TestCase(AttributeType.Water)]
    [TestCase(AttributeType.Fire)]
    [TestCase(AttributeType.Wind)]
    public void CreatePreviewCopy_属性耐性を写す(AttributeType attribute)
    {
        Assert.AreEqual(_original.GetAttributeResistance(attribute), _original.CreatePreviewCopy().GetAttributeResistance(attribute));
    }

    // 攻撃タイプ耐性を写す
    [Test]
    public void CreatePreviewCopy_攻撃タイプ耐性を写す()
    {
        Assert.AreEqual(_original.GetAttackTypeResistance(AttackType.Melee), _original.CreatePreviewCopy().GetAttackTypeResistance(AttackType.Melee));
    }

    // ---- 元との独立 ----

    // 写しの守備力を変えても、元の守備力は変わらない
    [Test]
    public void CreatePreviewCopy_写しの守備力を変えても元は変わらない()
    {
        var before = _original.Defense;
        var copy = _original.CreatePreviewCopy();

        copy.Defense -= 50f;

        Assert.AreEqual(before, _original.Defense);
    }

    // 写しの属性耐性を書き換えても(耐性ダウンの付与と同じ書き方)、元の耐性は変わらない
    [Test]
    public void CreatePreviewCopy_写しの属性耐性を書き換えても元は変わらない()
    {
        var before = _original.GetAttributeResistance(AttributeType.Water);
        var copy = _original.CreatePreviewCopy();

        copy.AddAttributeResistance(AttributeType.Water, -0.125f);

        Assert.AreEqual(before, _original.GetAttributeResistance(AttributeType.Water));
    }

    // 写しに、元が持っていない属性の耐性を足しても、元にエントリは増えない
    [Test]
    public void CreatePreviewCopy_写しに新しい属性の耐性を足しても元にエントリは増えない()
    {
        var before = _original.AttributeResistance.Count;
        var copy = _original.CreatePreviewCopy();

        copy.AddAttributeResistance(AttributeType.Wind, -0.25f);

        Assert.AreEqual(before, _original.AttributeResistance.Count);
    }

    // 写しを作った後に元の耐性が変わっても、写しの耐性は変わらない
    [Test]
    public void CreatePreviewCopy_元の属性耐性が後で変わっても写しは変わらない()
    {
        var copy = _original.CreatePreviewCopy();
        var before = copy.GetAttributeResistance(AttributeType.Fire);

        _original.AddAttributeResistance(AttributeType.Fire, -0.5f);

        Assert.AreEqual(before, copy.GetAttributeResistance(AttributeType.Fire));
    }

    // 写しのHPを減らしても、元のHPは変わらない
    [Test]
    public void CreatePreviewCopy_写しのHPを減らしても元は変わらない()
    {
        var before = _original.CurrentHp.CurrentValue;
        var copy = _original.CreatePreviewCopy();

        copy.ApplyDamage(100);

        Assert.AreEqual(before, _original.CurrentHp.CurrentValue);
    }
}
