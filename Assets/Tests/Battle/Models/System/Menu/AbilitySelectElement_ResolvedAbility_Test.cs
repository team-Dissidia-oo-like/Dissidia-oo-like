using NUnit.Framework;
using UnityEngine;

// AbilitySelectElementに追加される、すり替わり先のアビリティ(ResolvedAbility)を検証する(ticket-265)。
// 仕様: コンストラクタの省略可能引数resolvedAbility(既定null)で受け取り、省略(null)時はAbilityと同じ。
public class AbilitySelectElement_ResolvedAbility_Test
{
    AbilityDataAsset _ability;
    AbilityDataAsset _variant;

    [SetUp]
    public void SetUp()
    {
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _variant = ScriptableObject.CreateInstance<AbilityDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_ability);
        Object.DestroyImmediate(_variant);
    }

    // resolvedAbilityを省略して生成すると、ResolvedAbilityはAbilityと同じになる
    [Test]
    public void コンストラクタ_resolvedAbilityを省略するとResolvedAbilityはAbilityと同じになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, "疾風斬り+");

        Assert.AreSame(_ability, element.ResolvedAbility);
    }

    // 従来どおりの2引数で生成しても、ResolvedAbilityはAbilityと同じになる
    [Test]
    public void コンストラクタ_2引数で生成するとResolvedAbilityはAbilityと同じになる()
    {
        var element = new AbilitySelectElement(_ability, 0);

        Assert.AreSame(_ability, element.ResolvedAbility);
    }

    // resolvedAbilityに明示的にnullを渡すと、ResolvedAbilityはAbilityと同じになる(nullにはならない)
    [Test]
    public void コンストラクタ_resolvedAbilityにnullを渡すとResolvedAbilityはAbilityと同じになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, null, resolvedAbility: null);

        Assert.AreSame(_ability, element.ResolvedAbility);
    }

    // resolvedAbilityを渡して生成すると、ResolvedAbilityでその値を取得できる
    [Test]
    public void コンストラクタ_resolvedAbilityを渡すとResolvedAbilityで取得できる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, "憑依斬(濡鳥)", resolvedAbility: _variant);

        Assert.AreSame(_variant, element.ResolvedAbility);
    }

    // resolvedAbilityを渡しても、Abilityは元の(すり替わる前の)アビリティのままになる
    [Test]
    public void コンストラクタ_resolvedAbilityを渡してもAbilityは元のアビリティのままになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, "憑依斬(濡鳥)", resolvedAbility: _variant);

        Assert.AreSame(_ability, element.Ability);
    }

    // resolvedAbilityを渡しても、Index・IsUsable・EnhancedNameは渡した値のまま保持される
    [Test]
    public void コンストラクタ_resolvedAbilityを渡しても他のプロパティは渡した値のままになる()
    {
        var element = new AbilitySelectElement(_ability, 2, false, "憑依斬(濡鳥)", resolvedAbility: _variant);

        Assert.AreEqual(2, element.Index);
        Assert.IsFalse(element.IsUsable);
        Assert.AreEqual("憑依斬(濡鳥)", element.EnhancedName);
    }

    // resolvedAbilityにAbility自身を渡すと、ResolvedAbilityはAbilityと同じになる
    [Test]
    public void コンストラクタ_resolvedAbilityにAbility自身を渡すとResolvedAbilityはAbilityと同じになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, null, resolvedAbility: _ability);

        Assert.AreSame(_ability, element.ResolvedAbility);
    }
}
