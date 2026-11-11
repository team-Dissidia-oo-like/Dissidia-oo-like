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

    // ---- helpers ----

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
