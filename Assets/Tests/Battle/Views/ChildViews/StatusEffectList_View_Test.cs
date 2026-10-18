using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// StatusEffectList_Viewは状態効果アイコン列。Bind(Observable)の時点でアイコンを10個(MaxSlotCount)生成して非表示で待機させ、
// 一覧が流れてくるたびに前回の一覧とKey(付与1回ごとの識別子)で比べて表示を更新する。
// - 新しく現れたKeyのアイコンはフェードイン(透明→不透明)で現れる
// - 消えたKeyのアイコンはフェードアウト(不透明→透明)し、消え終わるまで元の位置に残り、消え終わったら非表示に戻る
// - 前回もあったKeyのアイコンはフェードせず、表示だけ更新する
// - 表示中のアイコンの並びは一覧の順(付与順)に合わせる
// - フェードアウト中のものがあって空きが足りないときだけ、アイコンを追加で生成する
// フェードはアイコンのGameObjectのCanvasGroupのalphaをDOTweenで動かす。EditModeでは時間が進まないため、
// フェードの完了はDOTween.Completeで明示的に進めて検証する。
// テストではアイコンのプレハブ代わりに、子にUIを持つStatusEffectIcon_ChildViewのGameObjectを生成してprivateフィールドへ注入し、
// 一覧はSubjectから流す。どのアイコンにどの値が割り当てられたかは、残りターン表示(=Keyと同じ値にしてある)で識別する。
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
        DOTween.KillAll(); // 破棄するCanvasGroupを参照するTweenが次のテストへ持ち越されないようにする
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

    // ---- 生成と待機 ----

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

    // ---- 件数ぶんの表示 ----

    // 空の一覧(効果が何も付いていない)が流れると、アイコンはすべて非表示のまま
    [Test]
    public void Bind_空の一覧ではアイコンがすべて非表示()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList());

        Assert.AreEqual(0, CountActive());
    }

    // 1件の一覧では1個だけが表示される(空き枠は表示しない)
    [Test]
    public void Bind_1件の一覧では1個だけ表示される()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(1));

        Assert.AreEqual(1, CountActive());
    }

    // 3件の一覧では3個だけが表示され、残りは非表示(空き枠は表示しない)
    [Test]
    public void Bind_3件の一覧では3個だけ表示される()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(1, 2, 3));

        Assert.AreEqual(3, CountActive());
    }

    // 上限ちょうどの10件の一覧では10個すべてが表示される
    [Test]
    public void Bind_10件の一覧では10個すべて表示される()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(Enumerable.Range(1, 10).ToArray()));

        Assert.AreEqual(10, CountActive());
    }

    // ---- 並び順 ----

    // 表示中のアイコンは、一覧の順(付与順)に並ぶ
    [Test]
    public void Bind_表示中のアイコンは一覧の順に並ぶ()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(1, 2, 3));

        CollectionAssert.AreEqual(new[] { "1", "2", "3" }, ActiveTurnTexts());
    }

    // 後から付いた効果のアイコンは、既存のアイコンの後ろ(右端)に並ぶ
    [Test]
    public void Bind_後から付いた効果のアイコンは末尾に並ぶ()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2));
        CompleteFades();

        _source.OnNext(CreateList(1, 2, 3));

        CollectionAssert.AreEqual(new[] { "1", "2", "3" }, ActiveTurnTexts());
    }

    // 消え終わって待機に戻ったアイコンが使い回されても、表示中のアイコンは一覧の順に並ぶ
    [Test]
    public void Bind_使い回したアイコンも一覧の順に並ぶ()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2, 3));
        CompleteFades();
        _source.OnNext(CreateList(3)); // 1と2がフェードアウトして待機に戻る
        CompleteFades();

        _source.OnNext(CreateList(3, 4, 5)); // 待機に戻ったアイコンが4と5に使い回される

        CollectionAssert.AreEqual(new[] { "3", "4", "5" }, ActiveTurnTexts());
    }

    // ---- フェードイン ----

    // 新しく現れたKeyのアイコンは、表示された直後は透明(フェードインの開始時点)
    [Test]
    public void Bind_新しく現れたKeyのアイコンは直後は透明()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(1));

        Assert.AreEqual(0f, GetAlpha(ActiveIcons()[0]), 1e-5f);
    }

    // 新しく現れたKeyのアイコンは、フェードインが終わると不透明になる
    [Test]
    public void Bind_新しく現れたKeyのアイコンはフェードイン完了後に不透明()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1));

        CompleteFades();

        Assert.AreEqual(1f, GetAlpha(ActiveIcons()[0]), 1e-5f);
    }

    // 既存のアイコンがあるところへ新しいKeyが加わると、新しいアイコンだけがフェードインする(既存は不透明のまま)
    [Test]
    public void Bind_新しいKeyが加わっても既存のアイコンは不透明のまま()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1));
        CompleteFades();

        _source.OnNext(CreateList(1, 2));

        var icons = ActiveIcons();
        Assert.AreEqual(1f, GetAlpha(icons[0]), 1e-5f, "既存のKey(1)のアイコンはフェードしないはず");
        Assert.AreEqual(0f, GetAlpha(icons[1]), 1e-5f, "新しいKey(2)のアイコンはフェードインの開始時点のはず");
    }

    // プレハブにCanvasGroupが付いていなくても、フェードのためにアイコンへCanvasGroupが付く
    [Test]
    public void Bind_CanvasGroupが無いアイコンにはCanvasGroupが付く()
    {
        _view.Bind(_source);

        _source.OnNext(CreateList(1));

        Assert.IsNotNull(ActiveIcons()[0].GetComponent<CanvasGroup>());
    }

    // ---- フェードアウト ----

    // 消えたKeyのアイコンは、直後はまだ表示されたまま(フェードアウト中)
    [Test]
    public void Bind_消えたKeyのアイコンは直後はまだ表示されている()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2));
        CompleteFades();

        _source.OnNext(CreateList(2));

        CollectionAssert.AreEqual(new[] { "1", "2" }, ActiveTurnTexts());
    }

    // 消えたKeyのアイコンは、フェードアウトの開始時点では不透明
    [Test]
    public void Bind_消えたKeyのアイコンはフェードアウト開始時点では不透明()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1));
        CompleteFades();
        var icon = ActiveIcons()[0];

        _source.OnNext(CreateList());

        Assert.IsTrue(icon.gameObject.activeSelf, "前提: フェードアウト中は表示されたままのはず");
        Assert.AreEqual(1f, GetAlpha(icon), 1e-5f);
    }

    // 消えたKeyのアイコンは、フェードアウトが終わると非表示になる
    [Test]
    public void Bind_消えたKeyのアイコンはフェードアウト完了後に非表示()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2));
        CompleteFades();

        _source.OnNext(CreateList(2));
        CompleteFades();

        CollectionAssert.AreEqual(new[] { "2" }, ActiveTurnTexts());
    }

    // 件数が減った一覧が流れると、フェードアウトが終わった後に表示数が一覧の件数に戻る
    [Test]
    public void Bind_件数が減るとフェードアウト完了後に表示数が件数に戻る()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2, 3, 4, 5));
        CompleteFades();

        _source.OnNext(CreateList(1, 2));
        CompleteFades();

        Assert.AreEqual(2, CountActive());
    }

    // フェードアウト中のアイコンは、消え終わるまで元の位置に残る(新しいアイコンはその後ろに並ぶ)
    [Test]
    public void Bind_フェードアウト中のアイコンは元の位置に残る()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2, 3));
        CompleteFades();

        _source.OnNext(CreateList(2, 3, 4)); // 1が消え、4が新しく現れる

        CollectionAssert.AreEqual(new[] { "1", "2", "3", "4" }, ActiveTurnTexts());
    }

    // フェードアウトが終わった後は、残ったアイコンが一覧の順に並ぶ
    [Test]
    public void Bind_フェードアウト完了後は一覧の順に並ぶ()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2, 3));
        CompleteFades();

        _source.OnNext(CreateList(2, 3, 4));
        CompleteFades();

        CollectionAssert.AreEqual(new[] { "2", "3", "4" }, ActiveTurnTexts());
    }

    // ---- Keyが続くアイコン ----

    // 前回もあったKeyのアイコンは、残りターンが変わってもフェードしない(不透明のまま)
    [Test]
    public void Bind_前回もあったKeyのアイコンはフェードしない()
    {
        _view.Bind(_source);
        _source.OnNext(new[] { CreateData(key: 1, remainingTurns: 3) });
        CompleteFades();

        _source.OnNext(new[] { CreateData(key: 1, remainingTurns: 2) });

        var icons = ActiveIcons();
        Assert.AreEqual(1, icons.Length, "前提: 同じKeyなので表示は1個のままのはず");
        Assert.AreEqual(1f, GetAlpha(icons[0]), 1e-5f);
    }

    // 前回もあったKeyのアイコンは、表示(残りターン)だけが新しい値に更新される
    [Test]
    public void Bind_前回もあったKeyのアイコンは表示だけ更新される()
    {
        _view.Bind(_source);
        _source.OnNext(new[] { CreateData(key: 1, remainingTurns: 3) });
        CompleteFades();

        _source.OnNext(new[] { CreateData(key: 1, remainingTurns: 2) });

        CollectionAssert.AreEqual(new[] { "2" }, ActiveTurnTexts());
    }

    // ---- 使い回しと追加生成 ----

    // フェードアウト中のものが無い・空きが足りている間は、一覧が何度流れてもアイコンは生成し直されず10個のまま使い回される
    [Test]
    public void Bind_空きが足りている間はアイコンが10個のまま使い回される()
    {
        _view.Bind(_source);
        var iconsBefore = GetIcons();

        _source.OnNext(CreateList(1, 2, 3));
        CompleteFades();
        _source.OnNext(CreateList(Enumerable.Range(1, 10).ToArray()));
        CompleteFades();
        _source.OnNext(CreateList());
        CompleteFades();

        CollectionAssert.AreEqual(iconsBefore, GetIcons());
    }

    // フェードアウト中のものがあっても、空きが足りていればアイコンは追加生成されない
    [Test]
    public void Bind_フェードアウト中でも空きが足りていれば追加生成されない()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(1, 2, 3));
        CompleteFades();

        _source.OnNext(CreateList(2, 3, 4)); // 1がフェードアウト中、4が新しく現れる(表示は4個で10個に収まる)

        Assert.AreEqual(10, GetIcons().Length);
    }

    // 10個すべてを表示中に付け直しが起きると、フェードアウト中のものがあって空きが足りないため、アイコンが追加生成される
    [Test]
    public void Bind_フェードアウト中で空きが足りないときはアイコンが追加生成される()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(Enumerable.Range(1, 10).ToArray()));
        CompleteFades();

        _source.OnNext(CreateList(Enumerable.Range(2, 10).ToArray())); // 1がフェードアウト中、11が新しく現れる

        Assert.AreEqual(11, GetIcons().Length);
    }

    // 空きが足りずに追加生成した場合、フェードアウト中のものを含めて一時的に10個を超えて表示される
    [Test]
    public void Bind_空きが足りないときは一時的に10個を超えて表示される()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(Enumerable.Range(1, 10).ToArray()));
        CompleteFades();

        _source.OnNext(CreateList(Enumerable.Range(2, 10).ToArray()));

        Assert.AreEqual(11, CountActive());
    }

    // 一時的に10個を超えて表示されても、フェードアウトが終われば表示は一覧の件数に戻る
    [Test]
    public void Bind_10個を超えた表示もフェードアウト完了後は一覧の件数に戻る()
    {
        _view.Bind(_source);
        _source.OnNext(CreateList(Enumerable.Range(1, 10).ToArray()));
        CompleteFades();

        _source.OnNext(CreateList(Enumerable.Range(2, 10).ToArray()));
        CompleteFades();

        CollectionAssert.AreEqual(Enumerable.Range(2, 10).Select(i => i.ToString()), ActiveTurnTexts());
    }

    // ---- 破棄 ----

    // Bind後にViewのGameObjectが破棄されても、以降に一覧が流れて例外が発生しない(購読が解除されていること)
    [Test]
    public void Bind_View破棄後に一覧が流れても例外が発生しない()
    {
        _view.Bind(_source);

        Object.DestroyImmediate(_listObject);
        _created.Remove(_listObject);

        Assert.DoesNotThrow(() => _source.OnNext(CreateList(1, 2, 3)));
    }

    // 指定したKeyの値を並べた一覧を作る。残りターンはKeyと同じ値にして、どのアイコンにどの値が割り当てられたかを識別できるようにする
    static IReadOnlyList<StatusEffectIconData> CreateList(params int[] keys)
    {
        return keys.Select(key => CreateData(key, remainingTurns: key)).ToList();
    }

    static StatusEffectIconData CreateData(int key, int remainingTurns)
    {
        return new StatusEffectIconData(null, "仮", true, EffectFrame.None, remainingTurns, key);
    }

    // 各アイコンのフェード(CanvasGroupのalphaを動かすTween)を完了させる。
    // DOTween.CompleteAll()は他のテストクラスが残したTweenまで巻き込むため、このアイコン列のアイコンだけを対象にする
    void CompleteFades()
    {
        foreach (var icon in GetIcons())
        {
            var canvasGroup = icon.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                DOTween.Complete(canvasGroup);
            }
            DOTween.Complete(icon);
            DOTween.Complete(icon.gameObject);
        }
    }

    StatusEffectIcon_ChildView[] GetIcons() => _listObject.GetComponentsInChildren<StatusEffectIcon_ChildView>(true);

    // 表示中のアイコンを、ヒエラルキー上の並び順(=画面上の左からの並び)で返す
    StatusEffectIcon_ChildView[] ActiveIcons() => GetIcons().Where(icon => icon.gameObject.activeSelf).ToArray();

    int CountActive() => ActiveIcons().Length;

    // 表示中のアイコンの残りターン表示を、並び順で返す
    string[] ActiveTurnTexts() => ActiveIcons().Select(icon => GetRemainingTurnsText(icon).text).ToArray();

    static float GetAlpha(StatusEffectIcon_ChildView icon)
    {
        var canvasGroup = icon.GetComponent<CanvasGroup>();
        Assert.IsNotNull(canvasGroup, "フェード用のCanvasGroupがアイコンに付いていません");
        return canvasGroup.alpha;
    }

    static TMP_Text GetRemainingTurnsText(StatusEffectIcon_ChildView icon)
    {
        var field = typeof(StatusEffectIcon_ChildView).GetField("_remainingTurnsText", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "private field '_remainingTurnsText' が見つかりません");
        return (TMP_Text)field.GetValue(icon);
    }

    // アイコンのプレハブ代わり。Instantiateで子への参照が複製先へ付け替わるよう、UIはすべて子オブジェクトとして持たせる。
    // アイコン列の子として数えられないよう、StatusEffectList_Viewとは別の階層に置く。CanvasGroupはあえて付けない。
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
