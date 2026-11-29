using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AttackAttributeReleaseCondition.ShouldReleaseは、_requireAttribute/_requireAttackTypeの
// 有効フラグと実際の攻撃属性・攻撃タイプの一致を組み合わせたデシジョンテーブルで判定される。
// [SerializeField]のprivateフィールドはInspector相当の値としてリフレクション経由で設定する。
public class AttackAttributeReleaseCondition_Test
{
    AttackAttributeReleaseCondition _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<AttackAttributeReleaseCondition>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
    }

    // 属性・攻撃タイプのどちらも判定に使わない設定は、意図しない即時解除を避けるため常にfalseを返す
    [Test]
    public void ShouldRelease_属性も攻撃タイプも判定に使わない場合は常にfalse()
    {
        Configure(requireAttribute: false, attribute: AttributeType.Fire, requireAttackType: false, attackType: AttackType.Melee);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 属性のみを判定に使う設定で、攻撃の属性が一致すればtrue
    [Test]
    public void ShouldRelease_属性のみ判定_属性が一致すればtrue()
    {
        Configure(requireAttribute: true, attribute: AttributeType.Fire, requireAttackType: false, attackType: AttackType.Melee);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Ranged, 0, 0, 0, null, null));

        Assert.IsTrue(result, "攻撃タイプは判定に使わない設定のため、属性さえ一致すればtrueになるはず");
    }

    // 属性のみを判定に使う設定で、攻撃の属性が不一致ならfalse
    [Test]
    public void ShouldRelease_属性のみ判定_属性が不一致ならfalse()
    {
        Configure(requireAttribute: true, attribute: AttributeType.Fire, requireAttackType: false, attackType: AttackType.Melee);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Water, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 攻撃タイプのみを判定に使う設定で、攻撃タイプが一致すればtrue
    [Test]
    public void ShouldRelease_攻撃タイプのみ判定_攻撃タイプが一致すればtrue()
    {
        Configure(requireAttribute: false, attribute: AttributeType.Fire, requireAttackType: true, attackType: AttackType.Magic);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Water, AttackType.Magic, 0, 0, 0, null, null));

        Assert.IsTrue(result, "属性は判定に使わない設定のため、攻撃タイプさえ一致すればtrueになるはず");
    }

    // 攻撃タイプのみを判定に使う設定で、攻撃タイプが不一致ならfalse
    [Test]
    public void ShouldRelease_攻撃タイプのみ判定_攻撃タイプが不一致ならfalse()
    {
        Configure(requireAttribute: false, attribute: AttributeType.Fire, requireAttackType: true, attackType: AttackType.Magic);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Water, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 両方を判定に使う設定(AND判定)で、属性・攻撃タイプの両方が一致すればtrue
    [Test]
    public void ShouldRelease_両方判定_両方一致すればtrue()
    {
        Configure(requireAttribute: true, attribute: AttributeType.Thunder, requireAttackType: true, attackType: AttackType.Ranged);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Thunder, AttackType.Ranged, 0, 0, 0, null, null));

        Assert.IsTrue(result);
    }

    // 両方を判定に使う設定で、属性は一致するが攻撃タイプが不一致ならfalse(ANDのため片方だけでは解除しない)
    [Test]
    public void ShouldRelease_両方判定_属性のみ一致は不十分でfalse()
    {
        Configure(requireAttribute: true, attribute: AttributeType.Thunder, requireAttackType: true, attackType: AttackType.Ranged);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Thunder, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 両方を判定に使う設定で、攻撃タイプは一致するが属性が不一致ならfalse(ANDのため片方だけでは解除しない)
    [Test]
    public void ShouldRelease_両方判定_攻撃タイプのみ一致は不十分でfalse()
    {
        Configure(requireAttribute: true, attribute: AttributeType.Thunder, requireAttackType: true, attackType: AttackType.Ranged);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Wind, AttackType.Ranged, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 両方を判定に使う設定で、両方とも不一致ならfalse
    [Test]
    public void ShouldRelease_両方判定_両方不一致ならfalse()
    {
        Configure(requireAttribute: true, attribute: AttributeType.Thunder, requireAttackType: true, attackType: AttackType.Ranged);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Wind, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 属性の判定は列挙値のNone同士でも通常の一致判定として扱われる(境界値: 属性なし攻撃 vs 属性なし指定)
    [Test]
    public void ShouldRelease_属性None同士も一致として扱われる()
    {
        Configure(requireAttribute: true, attribute: AttributeType.None, requireAttackType: false, attackType: AttackType.Melee);

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.None, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsTrue(result);
    }

    // ownerパラメータは判定に使われないため、nullを渡しても例外を投げない
    [Test]
    public void ShouldRelease_ownerがnullでも例外を投げない()
    {
        Configure(requireAttribute: true, attribute: AttributeType.Fire, requireAttackType: false, attackType: AttackType.Melee);

        Assert.DoesNotThrow(() => _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null)));
    }

    void Configure(bool requireAttribute, AttributeType attribute, bool requireAttackType, AttackType attackType)
    {
        SetPrivateField(_condition, "_requireAttribute", requireAttribute);
        SetPrivateField(_condition, "_attribute", attribute);
        SetPrivateField(_condition, "_requireAttackType", requireAttackType);
        SetPrivateField(_condition, "_attackType", attackType);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません");
        field.SetValue(target, value);
    }
}
