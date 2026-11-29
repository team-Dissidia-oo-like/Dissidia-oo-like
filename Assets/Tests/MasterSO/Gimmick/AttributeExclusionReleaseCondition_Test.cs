using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AttributeExclusionReleaseCondition.ShouldReleaseは、_excludedAttributes(除外リスト)の
// 内容と実際の攻撃属性の一致判定で決まる。0-1-N・順序・Noneの扱い・重複要素などの観点で
// デシジョンテーブル的に検証する。[SerializeField]のprivateフィールドはInspector相当の値として
// リフレクション経由で設定する(AttackAttributeReleaseCondition_Testと同じ方針)。
public class AttributeExclusionReleaseCondition_Test
{
    AttributeExclusionReleaseCondition _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<AttributeExclusionReleaseCondition>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
    }

    // 除外リストが空(未設定)の場合、設定し忘れによる意図しない即時解除を避けるため常にfalse
    [Test]
    public void ShouldRelease_除外リストが空の場合は解除しない()
    {
        Configure(new List<AttributeType>());

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 除外リストに1件だけ登録されている場合、攻撃属性がそれと一致すれば解除しない
    [Test]
    public void ShouldRelease_除外リストに1件登録_攻撃属性が一致すれば解除しない()
    {
        Configure(new List<AttributeType> { AttributeType.Water });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Water, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 除外リストに1件だけ登録されている場合、攻撃属性が一致しなければ解除する
    [Test]
    public void ShouldRelease_除外リストに1件登録_攻撃属性が不一致なら解除する()
    {
        Configure(new List<AttributeType> { AttributeType.Water });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsTrue(result);
    }

    // 除外リストに複数件登録されている場合、攻撃属性がリスト先頭の要素と一致すれば解除しない
    [Test]
    public void ShouldRelease_除外リストに複数件登録_先頭要素と一致すれば解除しない()
    {
        Configure(new List<AttributeType> { AttributeType.Water, AttributeType.Earth, AttributeType.Dark });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Water, AttackType.Ranged, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 除外リストに複数件登録されている場合、攻撃属性がリスト末尾の要素と一致しても解除しない(走査順序に依存しないことの確認)
    [Test]
    public void ShouldRelease_除外リストに複数件登録_末尾要素と一致すれば解除しない()
    {
        Configure(new List<AttributeType> { AttributeType.Water, AttributeType.Earth, AttributeType.Dark });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Dark, AttackType.Ranged, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 除外リストに複数件登録されている場合、そのどれとも一致しなければ解除する
    [Test]
    public void ShouldRelease_除外リストに複数件登録_どれとも不一致なら解除する()
    {
        Configure(new List<AttributeType> { AttributeType.Water, AttributeType.Earth, AttributeType.Dark });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Ranged, 0, 0, 0, null, null));

        Assert.IsTrue(result);
    }

    // 除外リストにNoneが含まれる場合、無属性攻撃(None)は除外対象として扱われ解除しない(列挙値Noneの境界確認)
    [Test]
    public void ShouldRelease_除外リストにNoneを含む場合_攻撃属性がNoneなら解除しない()
    {
        Configure(new List<AttributeType> { AttributeType.None, AttributeType.Fire });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.None, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // 除外リストにNoneを含まない場合、無属性攻撃(None)は除外対象に含まれないため解除する
    [Test]
    public void ShouldRelease_除外リストにNoneを含まない場合_攻撃属性がNoneなら解除する()
    {
        Configure(new List<AttributeType> { AttributeType.Fire, AttributeType.Water });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.None, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsTrue(result);
    }

    // 除外リストに同じ属性が重複登録されていても、判定結果は重複が無い場合と変わらない
    [Test]
    public void ShouldRelease_除外リストに重複要素があっても判定結果は変わらない()
    {
        Configure(new List<AttributeType> { AttributeType.Fire, AttributeType.Fire, AttributeType.Fire });

        var resultMatched = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));
        var resultUnmatched = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Water, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(resultMatched);
        Assert.IsTrue(resultUnmatched);
    }

    // 除外リストに全属性が登録されている場合(極端な値)、どの属性で攻撃されても常に解除しない
    [Test]
    public void ShouldRelease_除外リストに全属性が登録されている場合は常に解除しない()
    {
        Configure(new List<AttributeType>
        {
            AttributeType.None,
            AttributeType.Fire,
            AttributeType.Water,
            AttributeType.Thunder,
            AttributeType.Wind,
            AttributeType.Earth,
            AttributeType.Light,
            AttributeType.Dark,
        });

        var result = _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Light, AttackType.Magic, 0, 0, 0, null, null));

        Assert.IsFalse(result);
    }

    // ownerパラメータは判定に使われないため、nullを渡しても例外を投げない
    [Test]
    public void ShouldRelease_ownerがnullでも例外を投げない()
    {
        Configure(new List<AttributeType> { AttributeType.Water });

        Assert.DoesNotThrow(() => _condition.ShouldRelease(null, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null)));
    }

    // 状態を書き換えない純粋な判定メソッドであるため、同じ攻撃を2回判定しても結果は変わらない(べき等性)
    [Test]
    public void ShouldRelease_同じ攻撃で2回判定しても結果は変わらない()
    {
        Configure(new List<AttributeType> { AttributeType.Water });
        var attack = new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null);

        var firstResult = _condition.ShouldRelease(null, attack);
        var secondResult = _condition.ShouldRelease(null, attack);

        Assert.AreEqual(firstResult, secondResult);
        Assert.IsTrue(firstResult);
    }

    void Configure(List<AttributeType> excludedAttributes)
    {
        SetPrivateField(_condition, "_excludedAttributes", excludedAttributes);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません");
        field.SetValue(target, value);
    }
}
