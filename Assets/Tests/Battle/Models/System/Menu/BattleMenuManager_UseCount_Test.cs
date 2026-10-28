using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// BattleMenuManagerが、アビリティの残り使用回数を選択肢に持たせ、回数切れの選択肢を確定させないことの検証。
// 根拠: Spec-Documents ticket/330 システム/アビリティ実行.md「使用回数」・登場クラス(BattleMenuManager・AbilitySelectElement)、
//   設計判断/アビリティ実行.md D-204・D-205
//   - 選択肢は一覧を出した時点(StartSelection)の残り回数(RemainingUses。無制限はnull)と最大回数(MaxUses)を持つ。数えるのは1回だけ
//   - 0回のアビリティは一覧に残るがIsUsable=falseで、Confirmしても確定しない(使用条件を満たさないときと同じ経路。D-146)
//   - 回数を減らすのはAbilityExecutor.Execute。メニューの確定(Confirm/ConfirmAlly)では減らさず、味方選択のキャンセルで戻れば減らない
// 使用者・対象は実在する生存キャラ。contextは本物の AbilityContext + AbilityUseManager。
public class BattleMenuManager_UseCount_Test
{
    AbilityUseTestFixture _f;
    BattleMenuManager _menu;

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture();
        _menu = new BattleMenuManager();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- 選択肢が持つ残り回数 ----

    // 一度も使っていない回数制限ありの選択肢は、残り=最大(3/3)を持つ
    [Test]
    public void StartSelection_未使用の回数制限ありの選択肢は最大と同じ残りを持つ()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };

        StartSelection();

        var element = Elements()[0];
        Assert.AreEqual(3, element.RemainingUses);
        Assert.AreEqual(3, element.MaxUses);
    }

    // 使った分だけ減った残り(2回使って1/3)を持つ
    [Test]
    public void StartSelection_使った分だけ減った残りを持つ()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.ExecuteTimes(ability, 2);

        StartSelection();

        var element = Elements()[0];
        Assert.AreEqual(1, element.RemainingUses);
        Assert.AreEqual(3, element.MaxUses);
    }

    // 無制限(MaxUses=0)の選択肢は、残り回数を持たない(null)。最大回数は0
    [Test]
    public void StartSelection_無制限の選択肢は残り回数を持たない()
    {
        var ability = _f.CreateAbility("メテオ", maxUses: 0);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };

        StartSelection();

        var element = Elements()[0];
        Assert.IsNull(element.RemainingUses);
        Assert.AreEqual(0, element.MaxUses);
    }

    // 無制限のアビリティは、何度使った後でも残り回数を持たない
    [Test]
    public void StartSelection_無制限の選択肢は使った後も残り回数を持たない()
    {
        var ability = _f.CreateAbility("メテオ", maxUses: 0);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.ExecuteTimes(ability, 3);

        StartSelection();

        Assert.IsNull(Elements()[0].RemainingUses);
    }

    // 回数制限あり・無制限・使い切りが混在するとき、選択肢ごとにそれぞれの残りが設定される(全部同じ値で埋められていない)
    [Test]
    public void StartSelection_混在すると選択肢ごとに残りが設定される()
    {
        var limited = _f.CreateAbility("水刃", maxUses: 6);
        var unlimited = _f.CreateAbility("メテオ", maxUses: 0);
        var exhausted = _f.CreateAbility("疾風斬り", maxUses: 1);
        _f.User.Abilities = new List<AbilityDataAsset> { limited, unlimited, exhausted };
        _f.Execute(exhausted);

        StartSelection();

        CollectionAssert.AreEqual(new int?[] { 6, null, 0 }, Elements().Select(e => e.RemainingUses).ToList());
        CollectionAssert.AreEqual(new[] { 6, 0, 1 }, Elements().Select(e => e.MaxUses).ToList());
    }

    // 残りの数え方も使用可否と同じく、一覧を出した時点の1回だけ。一覧を出した後に使っても選択肢の残りは変わらない
    [Test]
    public void StartSelection_一覧を出した後に使っても選択肢の残りは変わらない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        StartSelection();

        _f.Execute(ability);

        Assert.AreEqual(3, Elements()[0].RemainingUses);
        Assert.IsTrue(Elements()[0].IsUsable);
    }

    // StartSelectionをやり直すと、そのときの残りで数え直される
    [Test]
    public void StartSelection_やり直すと新しい残りで数え直される()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        StartSelection();
        _f.Execute(ability);

        StartSelection();

        Assert.AreEqual(2, Elements()[0].RemainingUses);
    }

    // ---- 0回のアビリティ ----

    // 0回のアビリティは一覧から消えず、IsUsable=falseで残る(グレー表示の元)
    [Test]
    public void StartSelection_0回のアビリティは一覧に残り使えない選択肢になる()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Execute(ability);

        StartSelection();

        Assert.AreEqual(1, Elements().Count);
        Assert.AreSame(ability, Elements()[0].Ability);
        Assert.IsFalse(Elements()[0].IsUsable);
        Assert.AreEqual(0, Elements()[0].RemainingUses);
    }

    // 残りが1回でもあれば使える選択肢になる(0回との境界)
    [Test]
    public void StartSelection_残り1回のアビリティは使える選択肢になる()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 2);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Execute(ability);

        StartSelection();

        Assert.IsTrue(Elements()[0].IsUsable);
        Assert.AreEqual(1, Elements()[0].RemainingUses);
    }

    // 0回の選択肢でConfirmしても、OnSelectionConfirmedは発火しない
    [Test]
    public void Confirm_0回の選択肢ではOnSelectionConfirmedが発火しない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Execute(ability);
        StartSelection();
        var fired = false;
        using var subscription = _menu.OnSelectionConfirmed.Subscribe(_ => fired = true);

        _menu.Confirm(0, 0);

        Assert.IsFalse(fired);
    }

    // 0回の選択肢でConfirmしても、一覧は消えず選択が続く
    [Test]
    public void Confirm_0回の選択肢では一覧が消えない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Execute(ability);
        StartSelection();

        _menu.Confirm(0, 0);

        Assert.AreEqual(1, Elements().Count);
        Assert.IsNull(_menu.LastConfirmedAbility);
    }

    // 0回のSingleAllyの選択肢でConfirmしても、味方選択へ遷移しない
    [Test]
    public void Confirm_0回のSingleAllyの選択肢では味方選択へ遷移しない()
    {
        var ability = _f.CreateAbility("癒し", maxUses: 1, target: AbilityTarget.SingleAlly);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.Execute(ability, target: _f.Ally);
        StartSelection();

        _menu.Confirm(0, 0);

        Assert.IsFalse(_menu.IsSelectingAlly.CurrentValue);
    }

    // 0回の選択肢と残りのある選択肢が混在するとき、残りのある選択肢は確定できる
    [Test]
    public void Confirm_混在する一覧で残りのある選択肢は確定できる()
    {
        var exhausted = _f.CreateAbility("疾風斬り", maxUses: 1);
        var remaining = _f.CreateAbility("水刃", maxUses: 6);
        _f.User.Abilities = new List<AbilityDataAsset> { exhausted, remaining };
        _f.Execute(exhausted);
        StartSelection();
        BattleAbilitySelection? confirmed = null;
        using var subscription = _menu.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _menu.Confirm(0, 0);
        Assert.IsFalse(confirmed.HasValue, "事前条件として0回の選択肢は確定できないこと");
        _menu.Confirm(1, 0);

        Assert.IsTrue(confirmed.HasValue);
        Assert.AreSame(remaining, confirmed.Value.Ability);
    }

    // 無制限の選択肢は、いくら使った後でも確定できる
    [Test]
    public void Confirm_無制限の選択肢は使った後でも確定できる()
    {
        var ability = _f.CreateAbility("メテオ", maxUses: 0);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _f.ExecuteTimes(ability, 10);
        StartSelection();
        BattleAbilitySelection? confirmed = null;
        using var subscription = _menu.OnSelectionConfirmed.Subscribe(s => confirmed = s);

        _menu.Confirm(0, 0);

        Assert.IsTrue(confirmed.HasValue);
    }

    // ---- 回数を減らすのはメニューではなくExecute(D-205) ----

    // メニューでConfirmして確定しただけでは、回数は減らない
    [Test]
    public void Confirm_確定しただけでは残りは減らない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        StartSelection();

        _menu.Confirm(0, 0);

        Assert.AreEqual(3, _f.Remaining(ability));
    }

    // SingleAllyで味方選択まで進み、キャンセルして戻っても残りは減らない
    [Test]
    public void CancelAllySelect_味方選択をキャンセルして戻っても残りは減らない()
    {
        var ability = _f.CreateAbility("癒し", maxUses: 3, target: AbilityTarget.SingleAlly);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        StartSelection();
        _menu.Confirm(0, 0);
        Assert.IsTrue(_menu.IsSelectingAlly.CurrentValue, "事前条件として味方選択に進んでいること");

        _menu.CancelAllySelect();

        Assert.AreEqual(3, _f.Remaining(ability));
        Assert.AreEqual(3, Elements()[0].RemainingUses);
    }

    // 味方選択で対象まで確定しても(ConfirmAlly)、メニューは回数を減らさない(減らすのはExecuteを呼ぶBattleLoop側)
    [Test]
    public void ConfirmAlly_対象を確定してもメニューは残りを減らさない()
    {
        var ability = _f.CreateAbility("癒し", maxUses: 3, target: AbilityTarget.SingleAlly);
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        StartSelection();
        _menu.Confirm(0, 0);

        _menu.ConfirmAlly(0);

        Assert.AreEqual(3, _f.Remaining(ability));
    }

    void StartSelection() => _menu.StartSelection(_f.User, _f.Characters, _f.Context());

    IReadOnlyList<AbilitySelectElement> Elements() => _menu.AbilitySelectElements.CurrentValue;
}
