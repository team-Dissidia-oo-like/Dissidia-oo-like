using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// StatusEffectOverhead_ChildViewは、キャラクター1体ぶんの状態効果アイコン列を、そのキャラクターの3Dモデルの頭上に追従表示する。
// 追従先の設定(SetTrackingTarget)でその場で1回位置を合わせ、以降はカメラ解像度が変わったときだけ座標を計算し直す
// (アビリティ中の移動には追従しない)。追従先の3Dモデルが破棄されていても例外にしない。
// アイコン列の中身はStatusEffectList_Viewが担い、Bindで受け取った一覧はそのままアイコン列へ渡す。
// バッチモードではAwakeが呼ばれないケースがあるため、Awakeに依存しない形で検証する(LateUpdateはリフレクションで直接呼ぶ)。
public class StatusEffectOverhead_ChildView_Test
{
    List<Object> _created;

    GameObject _viewObject;
    StatusEffectOverhead_ChildView _view;
    GameObject _listObject;
    StatusEffectList_View _list;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _viewObject = Spawn(new GameObject("StatusEffectOverhead_ChildView", typeof(RectTransform)));
        _view = _viewObject.AddComponent<StatusEffectOverhead_ChildView>();

        _listObject = new GameObject("StatusEffectList_View", typeof(RectTransform));
        _listObject.transform.SetParent(_viewObject.transform, false);
        _list = _listObject.AddComponent<StatusEffectList_View>();
        SetPrivateField(_list, "_iconPrefab", CreateIconPrefab());

        SetPrivateField(_view, "_statusEffectList", _list);
    }

    [TearDown]
    public void TearDown()
    {
        DOTween.KillAll(); // 破棄するアイコンを参照するフェードのTweenが次のテストへ持ち越されないようにする
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // ---- SetTrackingTarget ----

    // 追従先を設定した時点で、追従先のワールド座標+ワールドオフセットをCanvas座標へ変換した位置へ即座に合う
    [Test]
    public void SetTrackingTarget_設定した時点で頭上の位置へ合う()
    {
        var (canvasRect, camera) = CreateCanvasAndCamera();
        var target = CreateTarget(new Vector3(2, 0, 5));
        var worldOffset = new Vector3(0, 1.5f, 0);

        _view.SetTrackingTarget(target.transform, canvasRect, camera, worldOffset, Vector2.zero);

        var expected = WorldToCanvasUtility.Convert(target.transform.position + worldOffset, camera, canvasRect);
        Assert.AreEqual(expected, AnchoredPosition());
    }

    // Canvas座標のオフセット(敵パネルと重ならないよう上へずらす量)が、変換後の位置にそのまま足される
    [Test]
    public void SetTrackingTarget_Canvas座標のオフセットが変換後の位置に足される()
    {
        var (canvasRect, camera) = CreateCanvasAndCamera();
        var target = CreateTarget(new Vector3(2, 0, 5));
        var worldOffset = new Vector3(0, 1.5f, 0);
        var canvasOffset = new Vector2(0, 80);

        _view.SetTrackingTarget(target.transform, canvasRect, camera, worldOffset, canvasOffset);

        var expected = WorldToCanvasUtility.Convert(target.transform.position + worldOffset, camera, canvasRect) + canvasOffset;
        Assert.AreEqual(expected, AnchoredPosition());
    }

    // ワールドオフセットは追従先のワールド座標に足してから変換される(オフセットの有無で位置が変わる)
    [Test]
    public void SetTrackingTarget_ワールドオフセットが追従先の座標に足される()
    {
        var (canvasRect, camera) = CreateCanvasAndCamera();
        var target = CreateTarget(new Vector3(2, 0, 5));

        _view.SetTrackingTarget(target.transform, canvasRect, camera, Vector3.zero, Vector2.zero);
        var withoutOffset = AnchoredPosition();
        _view.SetTrackingTarget(target.transform, canvasRect, camera, new Vector3(0, 1.5f, 0), Vector2.zero);
        var withOffset = AnchoredPosition();

        Assert.Greater(withOffset.y, withoutOffset.y, "上向きのワールドオフセットを足すと、Canvas上でも上に表示されるはず");
    }

    // 別の追従先で設定し直すと、前回の値が残らず新しい追従先の位置へ合う
    [Test]
    public void SetTrackingTarget_設定し直すと新しい追従先の位置へ合う()
    {
        var (canvasRect, camera) = CreateCanvasAndCamera();
        var firstTarget = CreateTarget(new Vector3(2, 0, 5));
        var secondTarget = CreateTarget(new Vector3(-3, 0, 8));
        var worldOffset = new Vector3(0, 1.5f, 0);

        _view.SetTrackingTarget(firstTarget.transform, canvasRect, camera, worldOffset, Vector2.zero);
        var afterFirst = AnchoredPosition();
        _view.SetTrackingTarget(secondTarget.transform, canvasRect, camera, worldOffset, Vector2.zero);

        var expected = WorldToCanvasUtility.Convert(secondTarget.transform.position + worldOffset, camera, canvasRect);
        Assert.AreNotEqual(afterFirst, expected, "前提: 1回目と2回目の変換結果が異なる座標になっている必要がある");
        Assert.AreEqual(expected, AnchoredPosition());
    }

    // 破棄済みの追従先を渡されても例外にならない
    [Test]
    public void SetTrackingTarget_破棄済みの追従先でも例外にならない()
    {
        var (canvasRect, camera) = CreateCanvasAndCamera();
        var target = CreateTarget(new Vector3(2, 0, 5));
        var targetTransform = target.transform;
        Object.DestroyImmediate(target);
        _created.Remove(target);

        Assert.DoesNotThrow(() => _view.SetTrackingTarget(targetTransform, canvasRect, camera, Vector3.zero, Vector2.zero));
    }

    // ---- LateUpdate(解像度変化時だけの再計算) ----

    // 追従先を一度も設定していない状態でLateUpdateが呼ばれても、例外にならず位置も変わらない
    [Test]
    public void LateUpdate_追従先が未設定なら何もしない()
    {
        var before = AnchoredPosition();

        Assert.DoesNotThrow(() => InvokeLateUpdate(_view));

        Assert.AreEqual(before, AnchoredPosition());
    }

    // カメラ解像度が変わっていなければ、追従先が動いても座標は計算し直さない(アビリティ中の移動には追従しない)
    [Test]
    public void LateUpdate_解像度が変わっていなければ追従先が動いても再計算しない()
    {
        var (target, _, _, _) = SetupTrackingWithResolution(1280, 720);
        var before = AnchoredPosition();

        target.transform.position = new Vector3(-5, 0, 12);
        InvokeLateUpdate(_view);

        Assert.AreEqual(before, AnchoredPosition());
    }

    // カメラの幅だけが変わった場合も、座標を計算し直す
    [Test]
    public void LateUpdate_カメラの幅だけ変わった場合は再計算する()
    {
        var (target, camera, canvasRect, worldOffset) = SetupTrackingWithResolution(1280, 720);

        camera.targetTexture = Spawn(new RenderTexture(1920, 720, 0));
        InvokeLateUpdate(_view);

        Assert.AreEqual(WorldToCanvasUtility.Convert(target.transform.position + worldOffset, camera, canvasRect), AnchoredPosition());
    }

    // カメラの高さだけが変わった場合も、座標を計算し直す
    [Test]
    public void LateUpdate_カメラの高さだけ変わった場合は再計算する()
    {
        var (target, camera, canvasRect, worldOffset) = SetupTrackingWithResolution(1280, 720);

        camera.targetTexture = Spawn(new RenderTexture(1280, 1080, 0));
        InvokeLateUpdate(_view);

        Assert.AreEqual(WorldToCanvasUtility.Convert(target.transform.position + worldOffset, camera, canvasRect), AnchoredPosition());
    }

    // カメラの幅と高さが両方変わった場合も、座標を計算し直す
    [Test]
    public void LateUpdate_幅と高さが両方変わった場合は再計算する()
    {
        var (target, camera, canvasRect, worldOffset) = SetupTrackingWithResolution(1280, 720);

        camera.targetTexture = Spawn(new RenderTexture(1920, 1080, 0));
        InvokeLateUpdate(_view);

        Assert.AreEqual(WorldToCanvasUtility.Convert(target.transform.position + worldOffset, camera, canvasRect), AnchoredPosition());
    }

    // 解像度変化で計算し直すときも、Canvas座標のオフセットが足される
    [Test]
    public void LateUpdate_再計算時もCanvas座標のオフセットが足される()
    {
        var canvasOffset = new Vector2(0, 80);
        var (target, camera, canvasRect, worldOffset) = SetupTrackingWithResolution(1280, 720, canvasOffset);

        camera.targetTexture = Spawn(new RenderTexture(1920, 1080, 0));
        InvokeLateUpdate(_view);

        var expected = WorldToCanvasUtility.Convert(target.transform.position + worldOffset, camera, canvasRect) + canvasOffset;
        Assert.AreEqual(expected, AnchoredPosition());
    }

    // 計算し直した後は新しい解像度が基準になり、解像度がそのままなら追従先が動いても再計算しない
    [Test]
    public void LateUpdate_再計算後は新しい解像度が基準になり以降は再計算しない()
    {
        var (target, camera, _, _) = SetupTrackingWithResolution(1280, 720);
        camera.targetTexture = Spawn(new RenderTexture(1920, 1080, 0));
        InvokeLateUpdate(_view);
        var afterRecalculation = AnchoredPosition();

        target.transform.position = new Vector3(-8, 0, 20);
        InvokeLateUpdate(_view);

        Assert.AreEqual(afterRecalculation, AnchoredPosition());
    }

    // 追従先の3Dモデルが破棄された後にLateUpdateが呼ばれても例外にならない
    [Test]
    public void LateUpdate_追従先が破棄されていても例外にならない()
    {
        var (target, _, _, _) = SetupTrackingWithResolution(1280, 720);

        Object.DestroyImmediate(target);
        _created.Remove(target);

        Assert.DoesNotThrow(() => InvokeLateUpdate(_view));
    }

    // 追従先が破棄された後に解像度が変わってLateUpdateが呼ばれても例外にならない
    [Test]
    public void LateUpdate_追従先が破棄された後に解像度が変わっても例外にならない()
    {
        var (target, camera, _, _) = SetupTrackingWithResolution(1280, 720);
        Object.DestroyImmediate(target);
        _created.Remove(target);

        camera.targetTexture = Spawn(new RenderTexture(1920, 1080, 0));

        Assert.DoesNotThrow(() => InvokeLateUpdate(_view));
    }

    // ---- Bind ----

    // Bindで受け取った一覧は中のアイコン列へ渡り、アイコン列が一覧の件数ぶんアイコンを表示する
    [Test]
    public void Bind_受け取った一覧が中のアイコン列へ渡る()
    {
        using var source = new Subject<IReadOnlyList<StatusEffectIconData>>();

        _view.Bind(source);
        source.OnNext(new[]
        {
            new StatusEffectIconData(null, "仮", true, EffectFrame.None, 3, 1),
            new StatusEffectIconData(null, "仮", false, EffectFrame.None, 2, 2),
        });

        var activeIcons = _listObject.GetComponentsInChildren<StatusEffectIcon_ChildView>(true).Count(icon => icon.gameObject.activeSelf);
        Assert.AreEqual(2, activeIcons);
    }

    // Bindした時点で、中のアイコン列のアイコンが生成される(アイコン列のBindまで届いている)
    [Test]
    public void Bind_中のアイコン列のアイコンが生成される()
    {
        using var source = new Subject<IReadOnlyList<StatusEffectIconData>>();

        _view.Bind(source);

        Assert.AreEqual(10, _listObject.GetComponentsInChildren<StatusEffectIcon_ChildView>(true).Length);
    }

    Vector2 AnchoredPosition() => ((RectTransform)_view.transform).anchoredPosition;

    (RectTransform canvasRect, Camera camera) CreateCanvasAndCamera()
    {
        var canvasRect = (RectTransform)Spawn(new GameObject("Canvas", typeof(RectTransform))).transform;
        canvasRect.sizeDelta = new Vector2(1920, 1080);

        var camera = Spawn(new GameObject("Camera")).AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 1, -10);
        return (canvasRect, camera);
    }

    GameObject CreateTarget(Vector3 position)
    {
        var target = Spawn(new GameObject("Target"));
        target.transform.position = position;
        return target;
    }

    // LateUpdateの再計算判定テスト用の共通セットアップ。
    // Camera.pixelWidth/pixelHeightはRenderTextureをtargetTextureに設定することで、実際の画面サイズに依存せず決定的に制御できる
    (GameObject target, Camera camera, RectTransform canvasRect, Vector3 worldOffset) SetupTrackingWithResolution(int pixelWidth, int pixelHeight, Vector2 canvasOffset = default)
    {
        var (canvasRect, camera) = CreateCanvasAndCamera();
        camera.targetTexture = Spawn(new RenderTexture(pixelWidth, pixelHeight, 0));

        var target = CreateTarget(new Vector3(2, 0, 5));
        var worldOffset = new Vector3(0, 1.5f, 0);

        _view.SetTrackingTarget(target.transform, canvasRect, camera, worldOffset, canvasOffset);

        return (target, camera, canvasRect, worldOffset);
    }

    // privateなLateUpdateをリフレクション経由で直接呼ぶ。EditModeテストではUnityがライフサイクルメソッドを自動実行しないため
    static void InvokeLateUpdate(StatusEffectOverhead_ChildView view)
    {
        var method = view.GetType().GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "private method 'LateUpdate' が見つかりません");
        method.Invoke(view, null);
    }

    // アイコンのプレハブ代わり。Instantiateで子への参照が複製先へ付け替わるよう、UIはすべて子オブジェクトとして持たせる。
    // アイコン列の子として数えられないよう、別の階層に置く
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
