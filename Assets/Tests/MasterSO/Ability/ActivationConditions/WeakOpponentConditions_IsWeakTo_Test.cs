using NUnit.Framework;
using UnityEngine;
using static ActivationConditionTestHelper;

// 敵AIの発動条件「弱点の相手がいる」「弱点でない(耐性0以上)相手が指定数以上いる」が、弱点の唯一の定義 CharacterStatus.IsWeakTo を通して判定することの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/敵AI/発動条件.md(「弱点」は戦闘で弱点を突く判定と同じ定義 IsWeakTo)、
//       設計判断/アビリティ実行.md D-224(ダメージ計算の印付け・三日月の兜・敵AIの発動条件は、直接 `< 0f` と書かず IsWeakTo を通す)
// 既存の AttributeWeakOpponentConditionDataAsset_Test / AttributeResistantOpponentCountConditionDataAsset_Test は耐性の値の境界を見ている。
// ここでは、IsWeakTo と「耐性 < 0」が食い違う唯一の入力(無属性)で、条件が IsWeakTo の側に従うことを確かめる。
// 設計書から決めきれず、こう仮定した点:
// - 条件の設定項目は既存テストと同じ public AttributeType Attribute(と RequiredCount)
// - 属性が無属性(None)のとき、無属性の耐性が負でも「弱点の相手がいる」は成立せず、「弱点でない相手」には数えられる(IsWeakTo が false を返すため)
public class WeakOpponentConditions_IsWeakTo_Test
{
    AttributeWeakOpponentConditionDataAsset _weak;
    AttributeResistantOpponentCountConditionDataAsset _resistant;
    AbilityDataAsset _ability;

    [SetUp]
    public void SetUp()
    {
        _weak = ScriptableObject.CreateInstance<AttributeWeakOpponentConditionDataAsset>();
        _weak.Attribute = AttributeType.None;
        _resistant = ScriptableObject.CreateInstance<AttributeResistantOpponentCountConditionDataAsset>();
        _resistant.Attribute = AttributeType.None;
        _resistant.RequiredCount = 1;
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_weak);
        Object.DestroyImmediate(_resistant);
        Object.DestroyImmediate(_ability);
    }

    // 属性が無属性なら、無属性の耐性が負の相手でも「弱点の相手がいる」は成立しない(IsWeakTo は無属性を弱点にしない)
    [Test]
    public void AttributeWeakOpponent_無属性は耐性が負でも成立しない()
    {
        var target = PlayerWithResistance("p0", AttributeType.None, -0.5f);

        Assert.IsFalse(_weak.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 無属性の耐性が負の相手は、「弱点でない相手が指定数以上いる」に数えられる(IsWeakTo が false のため)
    [Test]
    public void AttributeResistantOpponentCount_無属性は耐性が負でも弱点でない側に数える()
    {
        var target = PlayerWithResistance("p0", AttributeType.None, -0.5f);

        Assert.IsTrue(_resistant.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 同じ相手でも、無属性以外の属性なら耐性が負で弱点になり、条件の結果が逆になる(火: 弱点の相手がいる=成立、弱点でない相手=数えない)
    [Test]
    public void 無属性以外では耐性が負なら弱点として扱う()
    {
        _weak.Attribute = AttributeType.Fire;
        _resistant.Attribute = AttributeType.Fire;
        var target = PlayerWithResistance("p0", AttributeType.Fire, -0.5f);

        Assert.IsTrue(_weak.IsSatisfied(Context(Enemy(), _ability, target)));
        Assert.IsFalse(_resistant.IsSatisfied(Context(Enemy(), _ability, target)));
    }

    // 判定は IsWeakTo と一致する: 同じ相手・同じ属性について、「弱点の相手がいる」の結果は IsWeakTo の結果と常に等しい(全属性)
    [TestCase(AttributeType.None)]
    [TestCase(AttributeType.Fire)]
    [TestCase(AttributeType.Water)]
    [TestCase(AttributeType.Thunder)]
    [TestCase(AttributeType.Wind)]
    [TestCase(AttributeType.Earth)]
    [TestCase(AttributeType.Light)]
    [TestCase(AttributeType.Dark)]
    public void AttributeWeakOpponent_結果はIsWeakToと一致する(AttributeType attribute)
    {
        _weak.Attribute = attribute;
        var target = PlayerWithResistance("p0", attribute, -0.25f);

        Assert.AreEqual(target.IsWeakTo(attribute), _weak.IsSatisfied(Context(Enemy(), _ability, target)));
    }
}
