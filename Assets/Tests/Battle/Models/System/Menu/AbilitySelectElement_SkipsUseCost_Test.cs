using NUnit.Framework;
using UnityEngine;

// AbilitySelectElement に追加される SkipsUseCost(このアビリティを使っても使用回数を消費しないか)の検証(ticket-385)。
// 根拠: Notionチケット#385「実装方針」
//   - AbilitySelectElement に bool SkipsUseCost を足す(コンストラクタの省略可能な引数、既定は false)
// 仮定: コンストラクタの引数名は skipsUseCost(既存の enhancedName・remainingUses などと同じくプロパティ名のcamelCase)。
public class AbilitySelectElement_SkipsUseCost_Test
{
    AbilityDataAsset _ability;

    [SetUp]
    public void SetUp()
    {
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _ability.MaxUses = 6;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_ability);
    }

    // 従来どおり2引数で生成すると、SkipsUseCost は false(既定)
    [Test]
    public void コンストラクタ_2引数で生成するとSkipsUseCostはfalseになる()
    {
        var element = new AbilitySelectElement(_ability, 0);

        Assert.IsFalse(element.SkipsUseCost);
    }

    // 残り回数まで渡しても skipsUseCost を省略すれば、SkipsUseCost は false(既定)
    [Test]
    public void コンストラクタ_skipsUseCostを省略するとSkipsUseCostはfalseになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, remainingUses: 3);

        Assert.IsFalse(element.SkipsUseCost);
    }

    // skipsUseCost に true を渡すと、SkipsUseCost は true
    [Test]
    public void コンストラクタ_skipsUseCostにtrueを渡すとSkipsUseCostはtrueになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, remainingUses: 3, skipsUseCost: true);

        Assert.IsTrue(element.SkipsUseCost);
    }

    // skipsUseCost に明示的に false を渡すと、SkipsUseCost は false
    [Test]
    public void コンストラクタ_skipsUseCostにfalseを渡すとSkipsUseCostはfalseになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, remainingUses: 3, skipsUseCost: false);

        Assert.IsFalse(element.SkipsUseCost);
    }

    // 使えない(isUsable=false)選択肢でも、skipsUseCost を渡せばそのまま保持される(使用可否とは独立)
    [Test]
    public void コンストラクタ_使えない選択肢でもSkipsUseCostは渡した値のままになる()
    {
        var element = new AbilitySelectElement(_ability, 0, false, remainingUses: 0, skipsUseCost: true);

        Assert.IsFalse(element.IsUsable);
        Assert.IsTrue(element.SkipsUseCost);
    }

    // skipsUseCost を渡しても、他のプロパティ(Ability・Index・IsUsable・EnhancedName・RemainingUses・ChargeRatio・MaxUses)は渡した値のまま
    [Test]
    public void コンストラクタ_skipsUseCostを渡しても他のプロパティは渡した値のままになる()
    {
        var element = new AbilitySelectElement(
            _ability, 2, false, enhancedName: "疾風斬り+", remainingUses: 4, chargeRatio: 0.5f, skipsUseCost: true);

        Assert.AreSame(_ability, element.Ability);
        Assert.AreSame(_ability, element.ResolvedAbility);
        Assert.AreEqual(2, element.Index);
        Assert.IsFalse(element.IsUsable);
        Assert.AreEqual("疾風斬り+", element.EnhancedName);
        Assert.AreEqual(4, element.RemainingUses);
        Assert.AreEqual(0.5f, element.ChargeRatio);
        Assert.AreEqual(6, element.MaxUses);
    }
}
