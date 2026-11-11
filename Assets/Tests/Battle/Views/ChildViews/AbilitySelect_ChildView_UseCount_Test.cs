using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// AbilitySelect_ChildViewの、残り使用回数の表示(「残り/最大」)とグレーアウトの検証。
// 根拠: Spec-Documents ticket/330 システム/アビリティ実行.md「使用回数」・登場クラス(AbilitySelect_ChildView)
//   - 回数に限りのあるアビリティは「残り/最大」(例: 3/6)を出す。無制限は何も出さない(テキストを隠す)
//   - 0回のアビリティは一覧に残り、枠と名前がグレーで表示される(使用条件を満たさないときと同じ。D-146)
//   - 通常のパネルと変化用パネルの両方が残り回数のテキストを持つ
// 設計書から決めきれず、こう仮定した点:
// - 残り回数のテキストは、_nameText とは別の、AbilitySelect_ChildView の TMP_Text 型のSerializeFieldで受ける
//   (フィールド名には依存せず、_nameText 以外の TMP_Text 型フィールドをリフレクションで探して注入する)
// - 「何も出さない」は、テキストが空文字、またはそのGameObjectが非アクティブのどちらか
// - 選択肢の残り回数は element.RemainingUses / MaxUses から取る。選択肢は本物の BattleMenuManager.StartSelection で作る
// EditModeではAwakeが走らないため、Awakeはリフレクションで明示的に呼ぶ(プレハブの元の色を覚える処理)。
public class AbilitySelect_ChildView_UseCount_Test
{
    AbilityUseTestFixture _f;
    BattleMenuManager _menu;
    AbilitySelect_ChildView _view;
    TextMeshProUGUI _nameText;
    TextMeshProUGUI _usesText;
    readonly List<Object> _viewObjects = new();

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture();
        _menu = new BattleMenuManager();

        var viewObject = Spawn(new GameObject("AbilitySelect_ChildView", typeof(RectTransform)));
        _view = viewObject.AddComponent<AbilitySelect_ChildView>();
        var frame = Spawn(new GameObject("Frame", typeof(RectTransform))).AddComponent<Image>();
        _nameText = Spawn(new GameObject("NameText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();
        _usesText = Spawn(new GameObject("UsesText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();

        SetPrivateField(_view, "_frameImage", frame);
        SetPrivateField(_view, "_nameText", _nameText);
        var usesField = typeof(AbilitySelect_ChildView)
            .GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(f => typeof(TMP_Text).IsAssignableFrom(f.FieldType) && f.Name != "_nameText");
        usesField.SetValue(_view, _usesText);

        typeof(AbilitySelect_ChildView).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_view, null);
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
        foreach (var obj in _viewObjects)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _viewObjects.Clear();
    }

    // ---- 「残り/最大」の表示 ----

    // 無制限のアビリティは何も出さない(テキストが空、または非アクティブ)
    [Test]
    public void Setup_無制限なら何も出さない()
    {
        var element = ElementOf(_f.CreateAbility("メテオ", maxUses: 0));

        _view.Setup(element);

        Assert.IsTrue(IsHidden(_usesText));
    }

    // 回数制限ありの表示から無制限の選択肢でSetupし直すと、前の「残り/最大」が残らず隠れる
    [Test]
    public void Setup_制限ありの後に無制限でSetupし直すと隠れる()
    {
        _view.Setup(ElementOf(_f.CreateAbility("水刃", maxUses: 6)));
        Assert.IsFalse(IsHidden(_usesText), "事前条件として1回目は表示されていること");

        _view.Setup(ElementOf(_f.CreateAbility("メテオ", maxUses: 0)));

        Assert.IsTrue(IsHidden(_usesText));
    }

    // ---- グレーアウト ----

    // 0回のアビリティは名前がグレーになる(通常の白より暗い)
    [Test]
    public void Setup_0回のアビリティは名前がグレーになる()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1);
        _f.Execute(ability);

        _view.Setup(ElementOf(ability));

        Assert.Less(_nameText.color.r, 1f);
        Assert.Less(_nameText.color.g, 1f);
        Assert.Less(_nameText.color.b, 1f);
    }

    // 残りのあるアビリティは名前がグレーにならない(元の色のまま)
    [Test]
    public void Setup_残りのあるアビリティは名前がグレーにならない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);

        _view.Setup(ElementOf(ability));

        Assert.AreEqual(Color.white, _nameText.color);
    }

    // 無制限のアビリティは名前がグレーにならない
    [Test]
    public void Setup_無制限のアビリティは名前がグレーにならない()
    {
        _view.Setup(ElementOf(_f.CreateAbility("メテオ", maxUses: 0)));

        Assert.AreEqual(Color.white, _nameText.color);
    }

    // ---- 残り回数だけの表示(ticket-385) ----
    // 根拠: Notionチケット#385「実装方針」
    //   - 残り回数は「残り/最大」ではなく、残り回数の数字だけで表示する
    //   - SkipsUseCost なら緑色(Inspectorで設定 = _skipUseCostColor)にする。使えないときのグレーは従来どおり乗算する

    // まだ1回も使っていない回数制限ありのアビリティは、最大回数の数字だけ(「6/6」ではなく「6」)を出す
    [Test]
    public void Setup_未使用なら残り回数の数字だけを出す()
    {
        _view.Setup(ElementOf(_f.CreateAbility("水刃", maxUses: 6)));

        Assert.IsFalse(IsHidden(_usesText));
        Assert.AreEqual("6", _usesText.text);
    }

    // 何回か使った後は、減った残り回数の数字だけ(「3/6」ではなく「3」)を出す
    [Test]
    public void Setup_使った後は減った残り回数の数字だけを出す()
    {
        var ability = _f.CreateAbility("水刃", maxUses: 6);
        _f.ExecuteTimes(ability, 3);

        _view.Setup(ElementOf(ability));

        Assert.AreEqual("3", _usesText.text);
    }

    // 使い切ったアビリティは隠さず「0」を出す
    [Test]
    public void Setup_使い切ったら0を出す()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1);
        _f.Execute(ability);

        _view.Setup(ElementOf(ability));

        Assert.IsFalse(IsHidden(_usesText));
        Assert.AreEqual("0", _usesText.text);
    }

    // 表示に区切りの「/」が含まれない(最大回数を併記しない)
    [Test]
    public void Setup_残り回数の表示に最大回数を併記しない()
    {
        _view.Setup(ElementOf(_f.CreateAbility("水刃", maxUses: 6)));

        StringAssert.DoesNotContain("/", _usesText.text);
    }

    // ---- 回数を消費しないときの緑色(ticket-385) ----

    // 使えて回数を消費しないとき、残り回数はInspectorで設定した緑色そのままで出る
    [Test]
    public void Setup_回数を消費しないなら残り回数がInspectorで設定した緑色になる()
    {
        SetPrivateField(_view, "_skipUseCostColor", SkipColor);

        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: true));

        AssertColor(SkipColor, _usesText.color);
    }

    // 回数を消費しないときでも、表示する数字は残り回数のまま
    [Test]
    public void Setup_回数を消費しないときも残り回数の数字を出す()
    {
        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: true));

        Assert.IsFalse(IsHidden(_usesText));
        Assert.AreEqual("3", _usesText.text);
    }

    // 回数を消費するとき(通常)は、残り回数は元の色のまま(緑にならない)
    [Test]
    public void Setup_回数を消費するなら残り回数は元の色のまま()
    {
        SetPrivateField(_view, "_skipUseCostColor", SkipColor);

        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: false));

        AssertColor(Color.white, _usesText.color);
    }

    // 使えず回数を消費しないとき、緑色にグレー(_unusableColor)が乗算される
    [Test]
    public void Setup_使えず回数を消費しないなら緑にグレーが乗算される()
    {
        SetPrivateField(_view, "_skipUseCostColor", SkipColor);
        SetPrivateField(_view, "_unusableColor", UnusableColor);

        _view.Setup(DirectElement(remainingUses: 0, isUsable: false, skipsUseCost: true));

        AssertColor(SkipColor * UnusableColor, _usesText.color);
    }

    // 使えず回数を消費するとき、残り回数は元の色にグレーが乗算される(従来どおり)
    [Test]
    public void Setup_使えず回数を消費するなら元の色にグレーが乗算される()
    {
        SetPrivateField(_view, "_skipUseCostColor", SkipColor);
        SetPrivateField(_view, "_unusableColor", UnusableColor);

        _view.Setup(DirectElement(remainingUses: 0, isUsable: false, skipsUseCost: false));

        AssertColor(Color.white * UnusableColor, _usesText.color);
    }

    // 緑色になるのは残り回数の数字だけで、アビリティ名は元の色のまま
    [Test]
    public void Setup_回数を消費しなくても名前は緑にならない()
    {
        SetPrivateField(_view, "_skipUseCostColor", SkipColor);

        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: true));

        AssertColor(Color.white, _nameText.color);
    }

    // 緑で表示した後に回数を消費する選択肢でSetupし直すと、緑が残らず元の色に戻る
    [Test]
    public void Setup_緑の後に回数を消費する選択肢でSetupし直すと元の色に戻る()
    {
        SetPrivateField(_view, "_skipUseCostColor", SkipColor);
        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: true));
        AssertColor(SkipColor, _usesText.color);

        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: false));

        AssertColor(Color.white, _usesText.color);
    }

    // グレーで表示した後に使える選択肢でSetupし直すと、グレーが累積せず緑そのものに戻る
    [Test]
    public void Setup_グレーの後に使える選択肢でSetupし直すとグレーが残らない()
    {
        SetPrivateField(_view, "_skipUseCostColor", SkipColor);
        SetPrivateField(_view, "_unusableColor", UnusableColor);
        _view.Setup(DirectElement(remainingUses: 0, isUsable: false, skipsUseCost: true));

        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: true));

        AssertColor(SkipColor, _usesText.color);
    }

    // _skipUseCostColorの既定値(Inspector未調整のとき)は緑系(Gが R・B より大きい)
    [Test]
    public void Setup_緑色の既定値は緑系()
    {
        _view.Setup(DirectElement(remainingUses: 3, isUsable: true, skipsUseCost: true));

        Assert.Greater(_usesText.color.g, _usesText.color.r);
        Assert.Greater(_usesText.color.g, _usesText.color.b);
    }

    // ---- helpers ----

    static readonly Color SkipColor = new(0.2f, 0.8f, 0.3f, 1f);
    static readonly Color UnusableColor = new(0.5f, 0.5f, 0.5f, 1f);

    // 選択肢の各値を直接指定して作る(SkipsUseCost・IsUsableの組み合わせを、Model層の判定と切り離して検証するため)
    AbilitySelectElement DirectElement(int? remainingUses, bool isUsable, bool skipsUseCost)
    {
        var ability = _f.CreateAbility("大地の魔力対象", maxUses: 6);
        return new AbilitySelectElement(ability, 0, isUsable: isUsable, remainingUses: remainingUses, skipsUseCost: skipsUseCost);
    }

    static void AssertColor(Color expected, Color actual)
    {
        Assert.AreEqual(expected.r, actual.r, 1e-4f, "r");
        Assert.AreEqual(expected.g, actual.g, 1e-4f, "g");
        Assert.AreEqual(expected.b, actual.b, 1e-4f, "b");
        Assert.AreEqual(expected.a, actual.a, 1e-4f, "a");
    }

    // 使用者のアビリティ1件だけの一覧を本物のBattleMenuManagerで出し、その選択肢を返す
    AbilitySelectElement ElementOf(AbilityDataAsset ability)
    {
        _f.User.Abilities = new List<AbilityDataAsset> { ability };
        _menu.StartSelection(_f.User, _f.Characters, _f.Context());
        return _menu.AbilitySelectElements.CurrentValue[0];
    }

    static bool IsHidden(TMP_Text text) => !text.gameObject.activeSelf || string.IsNullOrEmpty(text.text);

    GameObject Spawn(GameObject gameObject)
    {
        _viewObjects.Add(gameObject);
        return gameObject;
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(field, $"{target.GetType().Name} に {fieldName} フィールドがあること");
        field.SetValue(target, value);
    }

    // 内容が変化した表示名(EnhancedName)を返すアビリティ(変化用パネルの検証用)
    class EnhancedNameAbility : AbilityDataAsset
    {
        public string EnhancedNameToReturn;
        public override string ResolveEnhancedName(IAbilityContext context) => EnhancedNameToReturn;
    }
}
