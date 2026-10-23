using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// EnemyStatus_ChildViewはSerializeFieldでUI参照をInspector経由に受け取るMonoBehaviourのため、
// テストでは実際のUIコンポーネント(TextMeshProUGUI/Image/Slider)を生成し、リフレクションでprivateフィールドへ注入する。
public class EnemyStatus_ChildView_Test
{
    List<Object> _created;

    GameObject _viewObject;
    EnemyStatus_ChildView _view;

    TextMeshProUGUI _nameText;
    Image _idImage;
    Sprite _idAIcon;
    Sprite _idBIcon;
    Sprite _idCIcon;
    Slider _hpSlider;
    TextMeshProUGUI _hpText;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _viewObject = Spawn(new GameObject("EnemyStatus_ChildView", typeof(RectTransform)));
        _view = _viewObject.AddComponent<EnemyStatus_ChildView>();

        _nameText = Spawn(new GameObject("NameText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();
        _idImage = Spawn(new GameObject("IdImage", typeof(RectTransform))).AddComponent<Image>();
        _idAIcon = CreateSprite();
        _idBIcon = CreateSprite();
        _idCIcon = CreateSprite();
        _hpSlider = Spawn(new GameObject("HpSlider", typeof(RectTransform))).AddComponent<Slider>();
        _hpText = Spawn(new GameObject("HpText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();

        SetPrivateField(_view, "_nameText", _nameText);
        SetPrivateField(_view, "_idImage", _idImage);
        SetPrivateField(_view, "_idAIcon", _idAIcon);
        SetPrivateField(_view, "_idBIcon", _idBIcon);
        SetPrivateField(_view, "_idCIcon", _idCIcon);
        SetPrivateField(_view, "_hpSlider", _hpSlider);
        SetPrivateField(_view, "_hpText", _hpText);

        // EditModeテストではAddComponentしてもAwakeが呼ばれず、EnemyStatus_ChildViewがAwakeで
        // キャッシュする_rectTransformがnullのままになる。Awakeと同じ結果(自身のRectTransform)を
        // リフレクションで注入して前提を揃える(EntryMotion_ChildView_Testと同じ方針)
        SetPrivateField(_view, "_rectTransform", (RectTransform)_viewObject.transform);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // Setupで渡したCharacterStatus.Nameがそのまま名前表示へ反映される
    [Test]
    public void Setup_名前がそのまま表示される()
    {
        var character = CreateCharacter("スライムA", partyIndex: 0, maxHp: 100);

        _view.Setup(character);

        Assert.AreEqual("スライムA", _nameText.text);
    }

    // PartyIndex=0のときAアイコンが設定される
    [Test]
    public void Setup_PartyIndexが0のときAアイコンが設定される()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 100);

        _view.Setup(character);

        Assert.AreSame(_idAIcon, _idImage.sprite);
    }

    // PartyIndex=1のときBアイコンが設定される
    [Test]
    public void Setup_PartyIndexが1のときBアイコンが設定される()
    {
        var character = CreateCharacter("enemy", partyIndex: 1, maxHp: 100);

        _view.Setup(character);

        Assert.AreSame(_idBIcon, _idImage.sprite);
    }

    // PartyIndex=2(3体構成の3体目、想定内の値)のときCアイコンが設定される
    [Test]
    public void Setup_PartyIndexが2のときCアイコンが設定される()
    {
        var character = CreateCharacter("enemy", partyIndex: 2, maxHp: 100);

        _view.Setup(character);

        Assert.AreSame(_idCIcon, _idImage.sprite);
    }

    // 0/1以外の想定外の値(本来発生しない負値)を渡しても、switchのdefault分岐によりCアイコンへフォールバックし例外は投げない
    [Test]
    public void Setup_PartyIndexが想定外の負値でも例外を投げずCアイコンにフォールバックする()
    {
        var character = CreateCharacter("enemy", partyIndex: -1, maxHp: 100);

        Assert.DoesNotThrow(() => _view.Setup(character));
        Assert.AreSame(_idCIcon, _idImage.sprite);
    }

    // MaxHpに応じてスライダーの範囲(0〜MaxHp)が設定される
    [Test]
    public void Setup_スライダーの範囲がMaxHpに合わせて設定される()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 250);

        _view.Setup(character);

        Assert.AreEqual(0, _hpSlider.minValue);
        Assert.AreEqual(250, _hpSlider.maxValue);
    }

    // CharacterStatusのCurrentHpは生成時点で満タン(ReactiveProperty初期値)のため、
    // Setup直後のSubscribe即時発火によってスライダー値・テキストが満タン表示になる
    [Test]
    public void Setup_直後は満タンのHPがスライダーとテキストへ即時反映される()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 100);

        _view.Setup(character);

        Assert.AreEqual(100, _hpSlider.value);
        Assert.AreEqual("100%", _hpText.text);
    }

    // ApplyDamageによるHP変動がスライダー値とテキストへリアルタイムに反映される
    [Test]
    public void ApplyDamage_HP変動がスライダーとテキストへ反映される()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 100);
        _view.Setup(character);

        character.ApplyDamage(40);

        Assert.AreEqual(60, _hpSlider.value);
        Assert.AreEqual("60%", _hpText.text);
    }

    // 割り切れない割合(2/3=66.66...%)はMathf.RoundToIntにより切り上げ側へ丸められる
    [Test]
    public void ApplyDamage_端数のある割合は切り上げ方向に丸められる()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 3);
        _view.Setup(character);

        character.ApplyDamage(1); // 残りHP=2 -> 2/3*100 = 66.66...% -> 67%

        Assert.AreEqual("67%", _hpText.text);
    }

    // 割り切れない割合(1/3=33.33...%)はMathf.RoundToIntにより切り下げ側へ丸められる
    [Test]
    public void ApplyDamage_端数のある割合は切り下げ方向に丸められる()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 3);
        _view.Setup(character);

        character.ApplyDamage(2); // 残りHP=1 -> 1/3*100 = 33.33...% -> 33%

        Assert.AreEqual("33%", _hpText.text);
    }

    // 割合がちょうど37.5%(3/8)のとき、Mathf.RoundToIntの銀行丸め(最近接の偶数)により38%になる
    [Test]
    public void ApplyDamage_割合がちょうど37点5パーセントのとき銀行丸めで38パーセントになる()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 8);
        _view.Setup(character);

        character.ApplyDamage(5); // 残りHP=3 -> 3/8*100 = 37.5% -> 銀行丸めで偶数の38%

        Assert.AreEqual("38%", _hpText.text);
    }

    // 割合がちょうど62.5%(5/8)のとき、Mathf.RoundToIntの銀行丸め(最近接の偶数)により62%になる
    [Test]
    public void ApplyDamage_割合がちょうど62点5パーセントのとき銀行丸めで62パーセントになる()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 8);
        _view.Setup(character);

        character.ApplyDamage(3); // 残りHP=5 -> 5/8*100 = 62.5% -> 銀行丸めで偶数の62%

        Assert.AreEqual("62%", _hpText.text);
    }

    // HPが0(戦闘不能)になった場合、スライダー値・テキストともに0表示になる
    [Test]
    public void ApplyDamage_HPが0になると0パーセント表示になる()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 100);
        _view.Setup(character);

        character.ApplyDamage(100);

        Assert.AreEqual(0, _hpSlider.value);
        Assert.AreEqual("0%", _hpText.text);
    }

    // Setupを同一Viewに対して2回呼んでも(二重初期化)、その後のHP変動表示は壊れず正しい値のままになる
    [Test]
    public void Setup_二回呼び出しても以降のHP変動表示は正しいまま()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 100);

        _view.Setup(character);
        _view.Setup(character);
        character.ApplyDamage(30);

        Assert.AreEqual(70, _hpSlider.value);
        Assert.AreEqual("70%", _hpText.text);
    }

    // Setup後にViewのGameObjectが破棄されても、AddTo(this)による購読解除で以降のHP変動が例外を起こさない
    [Test]
    public void Setup_View破棄後のHP変動で例外が発生しない()
    {
        var character = CreateCharacter("enemy", partyIndex: 0, maxHp: 100);
        _view.Setup(character);

        Object.DestroyImmediate(_viewObject);
        _created.Remove(_viewObject);

        Assert.DoesNotThrow(() => character.ApplyDamage(10));
    }

    // SetTrackingTargetは対象のワールド座標+headOffsetをWorldToCanvasUtility.Convertへそのまま委譲する(パススルーの検証)
    [Test]
    public void SetTrackingTarget_変換結果をそのままanchoredPositionへ反映する()
    {
        var canvasRect = (RectTransform)Spawn(new GameObject("Canvas", typeof(RectTransform))).transform;
        canvasRect.sizeDelta = new Vector2(1920, 1080);

        var camera = Spawn(new GameObject("Camera")).AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 1, -10);

        var target = Spawn(new GameObject("Target"));
        target.transform.position = new Vector3(2, 0, 5);
        var headOffset = new Vector3(0, 1.5f, 0);

        var expected = WorldToCanvasUtility.Convert(target.transform.position + headOffset, camera, canvasRect);

        _view.SetTrackingTarget(target.transform, canvasRect, camera, headOffset);

        Assert.AreEqual(expected, ((RectTransform)_view.transform).anchoredPosition);
    }

    // SetTrackingTargetを異なるTransformで再度呼び出すと、前回の値が残らず最新の呼び出し内容でanchoredPositionが更新される
    [Test]
    public void SetTrackingTarget_再呼び出しで最新の位置に更新される()
    {
        var canvasRect = (RectTransform)Spawn(new GameObject("Canvas", typeof(RectTransform))).transform;
        canvasRect.sizeDelta = new Vector2(1920, 1080);

        var camera = Spawn(new GameObject("Camera")).AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 1, -10);

        var firstTarget = Spawn(new GameObject("FirstTarget"));
        firstTarget.transform.position = new Vector3(2, 0, 5);
        var secondTarget = Spawn(new GameObject("SecondTarget"));
        secondTarget.transform.position = new Vector3(-3, 0, 8);
        var headOffset = new Vector3(0, 1.5f, 0);

        _view.SetTrackingTarget(firstTarget.transform, canvasRect, camera, headOffset);
        var afterFirst = ((RectTransform)_view.transform).anchoredPosition;

        _view.SetTrackingTarget(secondTarget.transform, canvasRect, camera, headOffset);
        var expected = WorldToCanvasUtility.Convert(secondTarget.transform.position + headOffset, camera, canvasRect);

        Assert.AreEqual(expected, ((RectTransform)_view.transform).anchoredPosition);
        Assert.AreNotEqual(afterFirst, expected, "テストの前提として1回目と2回目の変換結果が異なる座標になっている必要があるため");
    }

    // ターゲット未設定(SetTrackingTargetを一度も呼んでいない)状態でLateUpdateを呼んでも、
    // _worldCameraが未設定のままアクセスされて例外になったりせず、何も起きない
    [Test]
    public void LateUpdate_ターゲット未設定のときは何もしない()
    {
        var beforePosition = ((RectTransform)_view.transform).anchoredPosition;

        Assert.DoesNotThrow(() => InvokeLateUpdate(_view));

        Assert.AreEqual(beforePosition, ((RectTransform)_view.transform).anchoredPosition);
    }

    // カメラの解像度(pixelWidth/pixelHeight)が前回の座標計算時点から変化していない場合、
    // ターゲットが動いていてもLateUpdateは座標変換を再実行しない(軽量な整数比較のみで済ませる分岐)
    [Test]
    public void LateUpdate_解像度が変化していない場合は再計算されない()
    {
        var (target, _, _, _) = SetupTrackingWithResolution(1280, 720);
        var beforePosition = ((RectTransform)_view.transform).anchoredPosition;

        target.transform.position = new Vector3(-5, 0, 12); // ターゲットを動かすが解像度は変えない

        InvokeLateUpdate(_view);

        Assert.AreEqual(beforePosition, ((RectTransform)_view.transform).anchoredPosition,
            "解像度が変わっていないため再計算されず、古い位置のままのはず");
    }

    // カメラの幅(pixelWidth)のみが変化した場合、高さが同じでもLateUpdateは座標変換を再実行する
    [Test]
    public void LateUpdate_カメラの幅のみ変化した場合は再計算される()
    {
        var (target, camera, canvasRect, headOffset) = SetupTrackingWithResolution(1280, 720);

        camera.targetTexture = Spawn(new RenderTexture(1920, 720, 0)); // 幅のみ変更

        InvokeLateUpdate(_view);

        var expected = WorldToCanvasUtility.Convert(target.transform.position + headOffset, camera, canvasRect);
        Assert.AreEqual(expected, ((RectTransform)_view.transform).anchoredPosition);
    }

    // カメラの高さ(pixelHeight)のみが変化した場合、幅が同じでもLateUpdateは座標変換を再実行する
    [Test]
    public void LateUpdate_カメラの高さのみ変化した場合は再計算される()
    {
        var (target, camera, canvasRect, headOffset) = SetupTrackingWithResolution(1280, 720);

        camera.targetTexture = Spawn(new RenderTexture(1280, 1080, 0)); // 高さのみ変更

        InvokeLateUpdate(_view);

        var expected = WorldToCanvasUtility.Convert(target.transform.position + headOffset, camera, canvasRect);
        Assert.AreEqual(expected, ((RectTransform)_view.transform).anchoredPosition);
    }

    // カメラの幅・高さの両方が変化した場合も、LateUpdateは座標変換を再実行する
    [Test]
    public void LateUpdate_幅と高さ両方変化した場合も再計算される()
    {
        var (target, camera, canvasRect, headOffset) = SetupTrackingWithResolution(1280, 720);

        camera.targetTexture = Spawn(new RenderTexture(1920, 1080, 0));

        InvokeLateUpdate(_view);

        var expected = WorldToCanvasUtility.Convert(target.transform.position + headOffset, camera, canvasRect);
        Assert.AreEqual(expected, ((RectTransform)_view.transform).anchoredPosition);
    }

    // 解像度変化による再計算が起きた後は、その新しい解像度がキャッシュされる。
    // 直後にターゲットだけ動かして再度LateUpdateを呼んでも(解像度自体は変わっていないため)再計算は行われない
    [Test]
    public void LateUpdate_再計算後は新しい解像度がキャッシュされ以降は再計算されない()
    {
        var (target, camera, canvasRect, headOffset) = SetupTrackingWithResolution(1280, 720);

        camera.targetTexture = Spawn(new RenderTexture(1920, 1080, 0));
        InvokeLateUpdate(_view); // ここで(1920, 1080)がキャッシュされる
        var afterFirstRecalculation = ((RectTransform)_view.transform).anchoredPosition;

        target.transform.position = new Vector3(-8, 0, 20); // 解像度を変えずターゲットだけ動かす
        InvokeLateUpdate(_view);

        Assert.AreEqual(afterFirstRecalculation, ((RectTransform)_view.transform).anchoredPosition,
            "解像度は(1920,1080)のまま変化していないため再計算されないはず");
    }

    // SetTrackingTarget後にターゲットが破棄されても、Unityの疑似null判定(破棄済みは==nullがtrue)による
    // 早期returnが効き、LateUpdateは例外を投げない
    [Test]
    public void LateUpdate_破棄済みターゲットに対して例外を投げない()
    {
        var (target, _, _, _) = SetupTrackingWithResolution(1280, 720);

        Object.DestroyImmediate(target);
        _created.Remove(target);

        Assert.DoesNotThrow(() => InvokeLateUpdate(_view));
    }

    // LateUpdateのキャッシュ判定テスト用の共通セットアップ。
    // Camera.pixelWidth/pixelHeightはRenderTextureをtargetTextureに設定することで、
    // 実際の画面サイズに依存せず任意の値へ決定的に制御できる
    (GameObject target, Camera camera, RectTransform canvasRect, Vector3 headOffset) SetupTrackingWithResolution(int pixelWidth, int pixelHeight)
    {
        var canvasRect = (RectTransform)Spawn(new GameObject("Canvas", typeof(RectTransform))).transform;
        canvasRect.sizeDelta = new Vector2(1920, 1080);

        var camera = Spawn(new GameObject("Camera")).AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 1, -10);
        camera.targetTexture = Spawn(new RenderTexture(pixelWidth, pixelHeight, 0));

        var target = Spawn(new GameObject("Target"));
        target.transform.position = new Vector3(2, 0, 5);
        var headOffset = new Vector3(0, 1.5f, 0);

        _view.SetTrackingTarget(target.transform, canvasRect, camera, headOffset);

        return (target, camera, canvasRect, headOffset);
    }

    // privateなLateUpdate(MonoBehaviourの自動呼び出しメッセージ)をリフレクション経由で直接起動する。
    // EditModeテストではUnityがライフサイクルメソッドを自動実行しないため、明示的に呼び出す必要がある
    static void InvokeLateUpdate(EnemyStatus_ChildView view)
    {
        var method = view.GetType().GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "private method 'LateUpdate' が見つかりません");
        method.Invoke(view, null);
    }

    static CharacterStatus CreateCharacter(string name, int partyIndex, int maxHp)
    {
        var character = new CharacterStatus(name, name, null, CharacterTeam.Enemy, speed: 10f, attack: 10f, defense: 0f, maxHp: maxHp);
        character.PartyIndex = partyIndex;
        return character;
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません");
        field.SetValue(target, value);
    }

    Sprite CreateSprite()
    {
        var texture = Spawn(new Texture2D(1, 1));
        return Spawn(Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero));
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
