using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// StatusEffectList_Viewは味方枠・敵パネルの中に置くアイコン列。Bind(Observable)の時点でアイコンを10個(MaxSlotCount)生成して
// 非表示で待機させ、一覧が流れてくるたびに先頭からN個にSet(値)して表示し、残りを非表示にする(生成し直さず使い回す)。
// テストではアイコンのプレハブ代わりに、子にUIを持つStatusEffectIcon_ChildViewのGameObjectを生成してprivateフィールドへ注入し、
// 一覧はSubjectから流す。
public class StatusEffectList_View_Test
{
    List<Object> _created;

    GameObject _listObject;
    StatusEffectList_View _view;
    Subject<IReadOnlyList<StatusEffectIconData>> _source;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _listObject = Spawn(new GameObject("StatusEffectList_View", typeof(RectTransform)));
        _view = _listObject.AddComponent<StatusEffectList_View>();
        SetPrivateField(_view, "_iconPrefab", CreateIconPrefab());

        _source = new Subject<IReadOnlyList<StatusEffectIconData>>();
    }

    [TearDown]
    public void TearDown()
    {
        _source.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // Bindした時点でアイコンが10個生成される
    [Test]
    public void Bind_アイコンが10個生成される()
    {
        _view.Bind(_source);

        Assert.AreEqual(10, GetIcons().Length);
    }

    // Bind直後(一覧がまだ流れていない間)は、生成したアイコンがすべて非表示で待機している
    [Test]
    public void Bind_一覧が流れるまではアイコンがすべて非表示()
    {
        _view.Bind(_source);

        Assert.IsTrue(GetIcons().All(icon => !icon.gameObject.activeSelf));
    }

    // 空の一覧(効果が何も付いていない)が流れると、アイコンはすべて非表示になる
    [Test]
    public void Bind_空の一覧ではアイコンがすべて非表示()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(0));

        Assert.AreEqual(0, CountActive());
    }

    // 1件の一覧では先頭の1個だけが表示される
    [Test]
    public void Bind_1件の一覧では先頭の1個だけ表示される()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(1));

        CollectionAssert.AreEqual(ExpectedActiveFlags(1), GetIcons().Select(icon => icon.gameObject.activeSelf));
    }

    // 3件の一覧では先頭から3個が表示され、残りの7個は非表示(空き枠は表示しない)
    [Test]
    public void Bind_3件の一覧では先頭から3個だけ表示される()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(3));

        CollectionAssert.AreEqual(ExpectedActiveFlags(3), GetIcons().Select(icon => icon.gameObject.activeSelf));
    }

    // 上限ちょうどの10件の一覧では10個すべてが表示される
    [Test]
    public void Bind_10件の一覧では10個すべて表示される()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(10));

        Assert.AreEqual(10, CountActive());
    }

    // 一覧の各値は、先頭のアイコンから順に(付与順を崩さずに)割り当てられる
    [Test]
    public void Bind_一覧の順番どおりに先頭のアイコンから割り当てられる()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(3));

        var icons = GetIcons();
        CollectionAssert.AreEqual(
            new[] { "1", "2", "3" },
            icons.Take(3).Select(icon => GetRemainingTurnsText(icon).text));
    }

    // 件数が減った一覧が流れると、余ったアイコンが非表示に戻る
    [Test]
    public void Bind_件数が減ると余ったアイコンが非表示に戻る()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(5));

        _source.OnNext(CreateList(2));

        CollectionAssert.AreEqual(ExpectedActiveFlags(2), GetIcons().Select(icon => icon.gameObject.activeSelf));
    }

    // 一覧が何度流れてもアイコンは生成し直されず、10個のまま使い回される
    [Test]
    public void Bind_一覧が何度流れてもアイコンは10個のまま使い回される()
    {
        _view.Bind(_source);
        var iconsBefore = GetIcons();

        _source.OnNext(CreateList(3));
        _source.OnNext(CreateList(10));
        _source.OnNext(CreateList(0));

        CollectionAssert.AreEqual(iconsBefore, GetIcons());
    }

    // 上限(10件)を超える一覧が流れても例外にならず、表示は10個まで(超えた分は表示されない)
    [Test]
    public void Bind_10件を超える一覧でも例外にならず表示は10個まで()
    {
        _view.Bind(_source);

        Assert.DoesNotThrow(() => _source.OnNext(CreateList(11)));
        Assert.AreEqual(10, GetIcons().Length);
        Assert.AreEqual(10, CountActive());
    }

    // Bind後にViewのGameObjectが破棄されても、以降に一覧が流れて例外が発生しない(購読が解除されていること)
    [Test]
    public void Bind_View破棄後に一覧が流れても例外が発生しない()
    {
        _view.Bind(_source);

        Object.DestroyImmediate(_listObject);
        _created.Remove(_listObject);

        Assert.DoesNotThrow(() => _source.OnNext(CreateList(3)));
    }

    // 残りターンを1,2,3…と連番にした一覧を作る(どのアイコンにどの値が割り当てられたかを識別するため)
    static IReadOnlyList<StatusEffectIconData> CreateList(int count)
    {
        return Enumerable.Range(1, count)
            .Select(i => new StatusEffectIconData(null, "仮", true, EffectFrame.None, i))
            .ToList();
    }

    static bool[] ExpectedActiveFlags(int activeCount)
    {
        return Enumerable.Range(0, 10).Select(i => i < activeCount).ToArray();
    }

    StatusEffectIcon_ChildView[] GetIcons() => _listObject.GetComponentsInChildren<StatusEffectIcon_ChildView>(true);

    int CountActive() => GetIcons().Count(icon => icon.gameObject.activeSelf);

    static TMP_Text GetRemainingTurnsText(StatusEffectIcon_ChildView icon)
    {
        var field = typeof(StatusEffectIcon_ChildView).GetField("_remainingTurnsText", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "private field '_remainingTurnsText' が見つかりません");
        return (TMP_Text)field.GetValue(icon);
    }

    // アイコンのプレハブ代わり。Instantiateで子への参照が複製先へ付け替わるよう、UIはすべて子オブジェクトとして持たせる。
    // アイコン列の子として数えられないよう、StatusEffectList_Viewとは別の階層に置く。
    StatusEffectIcon_ChildView CreateIconPrefab()
    {
        var prefabObject = Spawn(new GameObject("StatusEffectIconPrefab", typeof(RectTransform)));
        var icon = prefabObject.AddComponent<StatusEffectIcon_ChildView>();

        SetPrivateField(icon, "_iconImage", CreateChild<Image>(prefabObject, "IconImage"));
        SetPrivateField(icon, "_placeholderText", CreateChild<TextMeshProUGUI>(prefabObject, "PlaceholderText"));
        SetPrivateField(icon, "_frameImage", CreateChild<Image>(prefabObject, "FrameImage"));
        SetPrivateField(icon, "_remainingTurnsText", CreateChild<TextMeshProUGUI>(prefabObject, "RemainingTurnsText"));

        return icon;
    }

    static T CreateChild<T>(GameObject parent, string name) where T : Component
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent.transform, false);
        return child.AddComponent<T>();
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません");
        field.SetValue(target, value);
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
