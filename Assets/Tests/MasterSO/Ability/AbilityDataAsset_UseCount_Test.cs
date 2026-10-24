using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// AbilityDataAsset.MaxUses(最大回数。0=無制限)と、残り回数を見る IsUsable(IAbilityContext) の検証。
// 根拠: Spec-Documents ticket/330 設計判断/アビリティ実行.md D-204(IsUsableは残りが0なら使えないとする)・D-207(MaxUses=0は無制限)、
//   システム/アビリティ実行.md「使用回数」(0回のアビリティは一覧に残るが確定できない=使用条件を満たさないときと同じ扱い)
// 使用者・対象は実在する生存キャラで、残り回数は本物の AbilityContext + AbilityUseManager 越しに読む。
public class AbilityDataAsset_UseCount_Test
{
    AbilityUseTestFixture _f;

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- 既定値 ----

    // 新しく作ったアビリティの最大回数は0(無制限)。既存のアセットは入れ直さなくても今までどおり動く(D-207)
    [Test]
    public void MaxUses_既定は0で無制限()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _f.Created.Add(ability);

        Assert.AreEqual(0, ability.MaxUses);
    }

    // ---- 残りと使用可否 ----

    // 回数制限ありで一度も使っていなければ(残り=最大)使える
    [Test]
    public void IsUsable_まだ使っていなければ使える()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);

        Assert.IsTrue(_f.IsUsable(ability));
    }

    // 残りが1(あと1回)ならまだ使える(使えなくなる直前の境界)
    [Test]
    public void IsUsable_残り1なら使える()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.ExecuteTimes(ability, 2);
        Assert.AreEqual(1, _f.Remaining(ability), "事前条件として残り1になっていること");

        Assert.IsTrue(_f.IsUsable(ability));
    }

    // 残りが0になったら使えない(最大回数ちょうど使い切った境界)
    [Test]
    public void IsUsable_残り0なら使えない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.ExecuteTimes(ability, 3);
        Assert.AreEqual(0, _f.Remaining(ability), "事前条件として残り0になっていること");

        Assert.IsFalse(_f.IsUsable(ability));
    }

    // 最大回数が1のアビリティは、1回使うと使えなくなる
    [Test]
    public void IsUsable_最大1回のアビリティは1回使うと使えない()
    {
        var ability = _f.CreateAbility("一回きり", maxUses: 1);
        _f.Execute(ability);

        Assert.IsFalse(_f.IsUsable(ability));
    }

    // MaxUses=0(無制限)は、残りの数え方に関係なく常に使える
    [Test]
    public void IsUsable_無制限のアビリティは常に使える()
    {
        var ability = _f.CreateAbility("メテオ", maxUses: 0);

        Assert.IsTrue(_f.IsUsable(ability));
    }

    // 使えるかどうかは使用者自身の残りで決まり、別のキャラが使い切っていても影響しない
    [Test]
    public void IsUsable_別のキャラが使い切っていても使用者は使える()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.ExecuteTimes(ability, 3, _f.Ally);

        Assert.IsFalse(_f.IsUsable(ability, _f.Ally), "事前条件として使い切ったキャラは使えないこと");
        Assert.IsTrue(_f.IsUsable(ability, _f.User));
    }

    // 別のアビリティを使い切っても、使い切っていないアビリティは使える
    [Test]
    public void IsUsable_別のアビリティを使い切っても使えるものは使える()
    {
        var exhausted = _f.CreateAbility("水刃", maxUses: 1);
        var other = _f.CreateAbility("疾風斬り", maxUses: 6);
        _f.Execute(exhausted);

        Assert.IsFalse(_f.IsUsable(exhausted));
        Assert.IsTrue(_f.IsUsable(other));
    }

    // 戦闘の途中で数えた結果が、次の戦闘(新しいAbilityUseManager)の判定には持ち越されない
    [Test]
    public void IsUsable_次の戦闘では使い切ったアビリティも使える()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.ExecuteTimes(ability, 3);
        Assert.IsFalse(_f.IsUsable(ability), "事前条件として使い切っていること");

        var nextBattle = new AbilityUseTestFixture();
        try
        {
            Assert.IsTrue(nextBattle.IsUsable(ability));
        }
        finally
        {
            nextBattle.Dispose();
        }
    }

    // ---- 使用条件(RequiredBuffs)との組み合わせ ----

    // 残りがあっても、必要なバフをまとっていなければ使えない(回数が使用条件をすり抜けさせない)
    [Test]
    public void IsUsable_残りがあっても必要なバフが無ければ使えない()
    {
        var buff = _f.CreateBuff("青龍の加護");
        var ability = _f.CreateAbility("憑依斬", maxUses: 3);
        ability.RequiredBuffs = new[] { buff };

        Assert.IsFalse(_f.IsUsable(ability));
    }

    // 必要なバフをまとっていても、残りが0なら使えない(使用条件が回数切れを素通りさせない)
    [Test]
    public void IsUsable_必要なバフをまとっていても残り0なら使えない()
    {
        var buff = _f.CreateBuff("青龍の加護");
        var ability = _f.CreateAbility("憑依斬", maxUses: 1);
        ability.RequiredBuffs = new[] { buff };
        _f.Apply(_f.User, buff);
        _f.Execute(ability);
        Assert.AreEqual(0, _f.Remaining(ability), "事前条件として残り0になっていること");

        Assert.IsFalse(_f.IsUsable(ability));
    }

    // 必要なバフをまとっていて、残りもあれば使える
    [Test]
    public void IsUsable_必要なバフをまとっていて残りもあれば使える()
    {
        var buff = _f.CreateBuff("青龍の加護");
        var ability = _f.CreateAbility("憑依斬", maxUses: 3);
        ability.RequiredBuffs = new[] { buff };
        _f.Apply(_f.User, buff);

        Assert.IsTrue(_f.IsUsable(ability));
    }

    // ---- 派生アビリティ ----

    // IsUsableを上書きしていない派生(BuffConditionalAbilityDataAsset)でも、MaxUsesの残りが0なら使えない
    [Test]
    public void IsUsable_派生アビリティでも残り0なら使えない()
    {
        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.Name = "薙ぎ払い";
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>();
        ability.MaxUses = 1;
        ability.Target = AbilityTarget.Single;
        ability.AttackCount = 1;
        _f.Created.Add(ability);
        _f.Execute(ability);
        Assert.AreEqual(0, _f.Remaining(ability), "事前条件として残り0になっていること");

        Assert.IsFalse(_f.IsUsable(ability));
    }

    // 同じ派生アビリティでも、残りがあれば使える
    [Test]
    public void IsUsable_派生アビリティでも残りがあれば使える()
    {
        var ability = ScriptableObject.CreateInstance<BuffConditionalAbilityDataAsset>();
        ability.Name = "薙ぎ払い";
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>();
        ability.MaxUses = 12;
        _f.Created.Add(ability);

        Assert.IsTrue(_f.IsUsable(ability));
    }
}
