using NUnit.Framework;
using UnityEngine;

// AbilitySelectElementに追加される変化後の表示名(EnhancedName)とIsEnhancedを検証する(ticket-265)。
public class AbilitySelectElement_Test
{
    AbilityDataAsset _ability;

    [SetUp]
    public void SetUp()
    {
        _ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_ability);
    }

    // enhancedNameを省略して生成すると、EnhancedNameはnull(変化なし)になる
    [Test]
    public void コンストラクタ_enhancedNameを省略するとEnhancedNameはnullになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true);

        Assert.IsNull(element.EnhancedName);
    }

    // enhancedNameを省略して生成すると、IsEnhancedはfalseになる
    [Test]
    public void コンストラクタ_enhancedNameを省略するとIsEnhancedはfalseになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true);

        Assert.IsFalse(element.IsEnhanced);
    }

    // isUsableも省略した従来どおりの生成(2引数)でも、変化なし扱いになる
    [Test]
    public void コンストラクタ_2引数で生成するとIsEnhancedはfalseになる()
    {
        var element = new AbilitySelectElement(_ability, 0);

        Assert.IsFalse(element.IsEnhanced);
    }

    // enhancedNameを渡して生成すると、EnhancedNameでその値を取得できる
    [Test]
    public void コンストラクタ_enhancedNameを渡すとEnhancedNameで取得できる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, enhancedName: "疾風斬り+");

        Assert.AreEqual("疾風斬り+", element.EnhancedName);
    }

    // 空でないenhancedNameを渡して生成すると、IsEnhancedはtrueになる
    [Test]
    public void IsEnhanced_空でないenhancedNameならtrueになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, enhancedName: "疾風斬り+");

        Assert.IsTrue(element.IsEnhanced);
    }

    // 明示的にnullを渡して生成すると、IsEnhancedはfalseになる
    [Test]
    public void IsEnhanced_enhancedNameがnullならfalseになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, enhancedName: null);

        Assert.IsFalse(element.IsEnhanced);
    }

    // 空文字を渡して生成すると、IsEnhancedはfalseになる(空文字は変化なし扱い)
    [Test]
    public void IsEnhanced_enhancedNameが空文字ならfalseになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, enhancedName: "");

        Assert.IsFalse(element.IsEnhanced);
    }

    // 1文字だけのenhancedNameでも、空でなければIsEnhancedはtrueになる(長さの境界)
    [Test]
    public void IsEnhanced_1文字のenhancedNameでもtrueになる()
    {
        var element = new AbilitySelectElement(_ability, 0, true, enhancedName: "+");

        Assert.IsTrue(element.IsEnhanced);
    }

    // 使えない(isUsable=false)選択肢でも、enhancedNameを渡せば変化ありになる(使用可否と変化は独立)
    [Test]
    public void IsEnhanced_使えない選択肢でもenhancedNameがあればtrueになる()
    {
        var element = new AbilitySelectElement(_ability, 0, false, enhancedName: "疾風斬り+");

        Assert.IsFalse(element.IsUsable);
        Assert.IsTrue(element.IsEnhanced);
    }

    // enhancedNameを渡しても、Ability・Index・IsUsableは渡した値のまま保持される
    [Test]
    public void コンストラクタ_enhancedNameを渡しても他のプロパティは渡した値のままになる()
    {
        var element = new AbilitySelectElement(_ability, 3, false, enhancedName: "疾風斬り+");

        Assert.AreSame(_ability, element.Ability);
        Assert.AreEqual(3, element.Index);
        Assert.IsFalse(element.IsUsable);
    }
}
