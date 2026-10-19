using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// StatusEffectIcon_ChildViewは状態効果アイコン1個ぶんの表示。Set(StatusEffectIconData)で、
// 画像(未設定ならバフ=青系/デバフ=赤系の地に効果名の1文字目を載せた仮表示)・格の縁取り(無枠は縁取りなし)・残りターン数を描く。
// SerializeFieldでUI参照をInspector経由に受け取るMonoBehaviourのため、テストでは実際のUIコンポーネントを生成し、
// リフレクションでprivateフィールドへ注入する。
public class StatusEffectIcon_ChildView_Test
{
    List<Object> _created;

    GameObject _viewObject;
    StatusEffectIcon_ChildView _view;

    Image _iconImage;
    TextMeshProUGUI _placeholderText;
    Image _frameImage;
    TextMeshProUGUI _remainingTurnsText;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _viewObject = Spawn(new GameObject("StatusEffectIcon_ChildView", typeof(RectTransform)));
        _view = _viewObject.AddComponent<StatusEffectIcon_ChildView>();

        _iconImage = Spawn(new GameObject("IconImage", typeof(RectTransform))).AddComponent<Image>();
        _placeholderText = Spawn(new GameObject("PlaceholderText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();
        _frameImage = Spawn(new GameObject("FrameImage", typeof(RectTransform))).AddComponent<Image>();
        _remainingTurnsText = Spawn(new GameObject("RemainingTurnsText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();

        SetPrivateField(_view, "_iconImage", _iconImage);
        SetPrivateField(_view, "_placeholderText", _placeholderText);
        SetPrivateField(_view, "_frameImage", _frameImage);
        SetPrivateField(_view, "_remainingTurnsText", _remainingTurnsText);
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

    // 残りターン数がそのまま数字で表示される
    [Test]
    public void Set_残りターン数が数字で表示される()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        Assert.AreEqual("3", _remainingTurnsText.text);
    }

    // 残りターン1(期限切れ直前の境界)も数字で表示される
    [Test]
    public void Set_残りターン1も数字で表示される()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 1));

        Assert.AreEqual("1", _remainingTurnsText.text);
    }

    // 画像が用意されている効果は、その画像がアイコンに設定される
    [Test]
    public void Set_画像があればその画像が表示される()
    {
        var sprite = CreateSprite();

        _view.Set(CreateData(icon: sprite, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        Assert.AreSame(sprite, _iconImage.sprite);
    }

    // 画像が用意されている効果では、仮表示の文字は出ない
    [Test]
    public void Set_画像があれば仮表示の文字は出ない()
    {
        _view.Set(CreateData(icon: CreateSprite(), isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        Assert.IsFalse(IsTextShown(_placeholderText));
    }

    // 画像が用意されていない効果は、仮表示として効果名の1文字目が表示される
    [Test]
    public void Set_画像が無ければ仮表示の文字が表示される()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: "加"));

        Assert.IsTrue(IsTextShown(_placeholderText));
        Assert.AreEqual("加", _placeholderText.text);
    }

    // 画像が用意されていないバフは、青系の地で仮表示される
    [Test]
    public void Set_画像が無いバフは青系の地になる()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        var color = _iconImage.color;
        Assert.Greater(color.b, color.r, $"青系であれば青成分が赤成分より大きいはず(実際: {color})");
    }

    // 画像が用意されていないデバフは、赤系の地で仮表示される
    [Test]
    public void Set_画像が無いデバフは赤系の地になる()
    {
        _view.Set(CreateData(icon: null, isBuff: false, frame: EffectFrame.None, remainingTurns: 3));

        var color = _iconImage.color;
        Assert.Greater(color.r, color.b, $"赤系であれば赤成分が青成分より大きいはず(実際: {color})");
    }

    // 残りターン0以下の値が渡された場合も、加工せずそのまま数字で表示する
    [TestCase(0, "0")]
    [TestCase(-1, "-1")]
    public void Set_残りターン0以下もそのまま数字で表示される(int remainingTurns, string expected)
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: remainingTurns));

        Assert.AreEqual(expected, _remainingTurnsText.text);
    }

    // 画像が用意されている効果は、画像の色味を変えないようアイコンの色が白になる
    [Test]
    public void Set_画像があればアイコンの色は白になる()
    {
        _view.Set(CreateData(icon: CreateSprite(), isBuff: false, frame: EffectFrame.None, remainingTurns: 3));

        Assert.AreEqual(Color.white, _iconImage.color);
    }

    // 使い回しのため、画像なし(色の地)の後に画像ありでSetし直すと、アイコンの色が白に戻る
    [Test]
    public void Set_画像なしの後に画像ありでSetし直すとアイコンの色が白に戻る()
    {
        _view.Set(CreateData(icon: null, isBuff: false, frame: EffectFrame.None, remainingTurns: 3));

        _view.Set(CreateData(icon: CreateSprite(), isBuff: false, frame: EffectFrame.None, remainingTurns: 3));

        Assert.AreEqual(Color.white, _iconImage.color);
    }

    // 画像が無く効果名も空(仮表示の文字が空文字)の効果は、文字を出さない
    [Test]
    public void Set_画像が無く効果名が空なら文字は出ない()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: ""));

        Assert.IsFalse(IsTextShown(_placeholderText));
    }

    // 画像が無く効果名が空の効果でも、色の地(バフなら青系)は出る
    [Test]
    public void Set_画像が無く効果名が空でもバフなら青系の地になる()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: ""));

        var color = _iconImage.color;
        Assert.Greater(color.b, color.r, $"青系であれば青成分が赤成分より大きいはず(実際: {color})");
    }

    // 使い回しのため、文字ありの仮表示の後に効果名が空の値でSetし直すと、前の文字が残らない
    [Test]
    public void Set_文字ありの後に効果名が空でSetし直すと前の文字が残らない()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: "加"));

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: ""));

        Assert.IsFalse(IsTextShown(_placeholderText));
    }

    // 無枠の効果には縁取りが付かない
    [Test]
    public void Set_無枠なら縁取りが出ない()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        Assert.IsFalse(IsGraphicShown(_frameImage));
    }

    // 銀枠・金枠の効果には縁取りが付く
    [TestCase(EffectFrame.Silver)]
    [TestCase(EffectFrame.Gold)]
    public void Set_銀枠と金枠なら縁取りが出る(EffectFrame frame)
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: frame, remainingTurns: 3));

        Assert.IsTrue(IsGraphicShown(_frameImage));
    }

    // 銀枠と金枠は縁取りの色で区別される(同じ色にならない)
    [Test]
    public void Set_銀枠と金枠で縁取りの色が異なる()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Silver, remainingTurns: 3));
        var silverColor = _frameImage.color;

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Gold, remainingTurns: 3));
        var goldColor = _frameImage.color;

        Assert.AreNotEqual(silverColor, goldColor);
    }

    // ---- 銀枠・金枠の縁取り画像(_silverFrameSprite / _goldFrameSprite) ----

    // 銀枠の縁取り画像が設定されていれば、銀枠の効果では縁取りにその画像が出る
    [Test]
    public void Set_銀枠の画像が設定されていれば銀枠で縁取りにその画像が出る()
    {
        var (silverSprite, _) = SetFrameSprites();

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Silver, remainingTurns: 3));

        Assert.IsTrue(IsGraphicShown(_frameImage), "前提: 銀枠なので縁取りが出るはず");
        Assert.AreSame(silverSprite, _frameImage.sprite);
    }

    // 銀枠の縁取り画像が設定されていれば、縁取りの色は白になる(画像の色味を変えない)
    [Test]
    public void Set_銀枠の画像が設定されていれば縁取りの色は白になる()
    {
        SetFrameSprites();

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Silver, remainingTurns: 3));

        Assert.AreEqual(Color.white, _frameImage.color);
    }

    // 金枠の縁取り画像が設定されていれば、金枠の効果では縁取りにその画像が出る
    [Test]
    public void Set_金枠の画像が設定されていれば金枠で縁取りにその画像が出る()
    {
        var (_, goldSprite) = SetFrameSprites();

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Gold, remainingTurns: 3));

        Assert.IsTrue(IsGraphicShown(_frameImage), "前提: 金枠なので縁取りが出るはず");
        Assert.AreSame(goldSprite, _frameImage.sprite);
    }

    // 金枠の縁取り画像が設定されていれば、縁取りの色は白になる(画像の色味を変えない)
    [Test]
    public void Set_金枠の画像が設定されていれば縁取りの色は白になる()
    {
        SetFrameSprites();

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Gold, remainingTurns: 3));

        Assert.AreEqual(Color.white, _frameImage.color);
    }

    // 縁取り画像が設定されていても、無枠の効果には縁取りが出ない
    [Test]
    public void Set_縁取り画像が設定されていても無枠なら縁取りが出ない()
    {
        SetFrameSprites();

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        Assert.IsFalse(IsGraphicShown(_frameImage));
    }

    // 縁取り画像が未設定なら、従来どおり銀枠の色(_silverFrameColor)の単色で縁取りが出る
    [Test]
    public void Set_銀枠の画像が未設定なら銀枠の色の単色になる()
    {
        var silverColor = new Color(0.1f, 0.2f, 0.3f);
        SetPrivateField(_view, "_silverFrameColor", silverColor);

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Silver, remainingTurns: 3));

        Assert.IsTrue(_frameImage.sprite == null, "画像が未設定なので縁取りに画像は入らないはず");
        Assert.AreEqual(silverColor, _frameImage.color);
    }

    // 金枠の画像だけが設定されている場合、銀枠の効果は金枠の画像を流用せず銀枠の色の単色になる
    [Test]
    public void Set_金枠の画像だけ設定されているとき銀枠は金枠の画像を使わず単色になる()
    {
        var silverColor = new Color(0.1f, 0.2f, 0.3f);
        SetPrivateField(_view, "_silverFrameColor", silverColor);
        SetPrivateField(_view, "_goldFrameSprite", CreateSprite());

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Silver, remainingTurns: 3));

        Assert.IsTrue(_frameImage.sprite == null, "銀枠の画像は未設定なので縁取りに画像は入らないはず");
        Assert.AreEqual(silverColor, _frameImage.color);
    }

    // 使い回しのため、金枠の後に銀枠でSetし直すと、縁取りが銀枠の画像に切り替わる
    [Test]
    public void Set_金枠の後に銀枠でSetし直すと銀枠の画像に切り替わる()
    {
        var (silverSprite, _) = SetFrameSprites();
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Gold, remainingTurns: 3));

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Silver, remainingTurns: 3));

        Assert.IsTrue(IsGraphicShown(_frameImage), "前提: 銀枠なので縁取りが出るはず");
        Assert.AreSame(silverSprite, _frameImage.sprite);
    }

    // 使い回しのため、金枠→銀枠→無枠とSetし直すと、最後は縁取りが出ない
    [Test]
    public void Set_金枠から銀枠を経て無枠でSetし直すと縁取りが出ない()
    {
        SetFrameSprites();
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Gold, remainingTurns: 3));
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Silver, remainingTurns: 3));

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        Assert.IsFalse(IsGraphicShown(_frameImage));
    }

    // 使い回しのため、無枠の後に金枠でSetし直すと、縁取りが金枠の画像で再び出る
    [Test]
    public void Set_無枠の後に金枠でSetし直すと金枠の画像で縁取りが出る()
    {
        var (_, goldSprite) = SetFrameSprites();
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Gold, remainingTurns: 3));

        Assert.IsTrue(IsGraphicShown(_frameImage));
        Assert.AreSame(goldSprite, _frameImage.sprite);
    }

    // 使い回しのため、金枠を表示した後に無枠の値でSetし直すと縁取りが消える
    [Test]
    public void Set_金枠の後に無枠でSetし直すと縁取りが消える()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.Gold, remainingTurns: 3));

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        Assert.IsFalse(IsGraphicShown(_frameImage));
    }

    // 使い回しのため、画像ありの後に画像なしの値でSetし直すと仮表示の文字が出る
    [Test]
    public void Set_画像ありの後に画像なしでSetし直すと仮表示の文字が出る()
    {
        _view.Set(CreateData(icon: CreateSprite(), isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: "加"));

        _view.Set(CreateData(icon: null, isBuff: false, frame: EffectFrame.None, remainingTurns: 2, placeholderLetter: "攻"));

        Assert.IsTrue(IsTextShown(_placeholderText));
        Assert.AreEqual("攻", _placeholderText.text);
    }

    // 使い回しのため、画像なしの後に画像ありの値でSetし直すと仮表示の文字が消える
    [Test]
    public void Set_画像なしの後に画像ありでSetし直すと仮表示の文字が消える()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: "加"));

        _view.Set(CreateData(icon: CreateSprite(), isBuff: true, frame: EffectFrame.None, remainingTurns: 3, placeholderLetter: "加"));

        Assert.IsFalse(IsTextShown(_placeholderText));
    }

    // 使い回しのため、Setし直すと残りターン数が新しい値に置き換わる
    [Test]
    public void Set_Setし直すと残りターン数が置き換わる()
    {
        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 3));

        _view.Set(CreateData(icon: null, isBuff: true, frame: EffectFrame.None, remainingTurns: 2));

        Assert.AreEqual("2", _remainingTurnsText.text);
    }

    // Key(付与1回ごとの識別子)はアイコン1個の見た目には影響しないため、固定値を渡す
    static StatusEffectIconData CreateData(Sprite icon, bool isBuff, EffectFrame frame, int remainingTurns, string placeholderLetter = "仮")
    {
        return new StatusEffectIconData(icon, placeholderLetter, isBuff, frame, remainingTurns, 0);
    }

    // 銀枠・金枠の縁取り画像(別々のSprite)をprivateフィールドへ注入する
    (Sprite silver, Sprite gold) SetFrameSprites()
    {
        var silver = CreateSprite();
        var gold = CreateSprite();
        SetPrivateField(_view, "_silverFrameSprite", silver);
        SetPrivateField(_view, "_goldFrameSprite", gold);
        return (silver, gold);
    }

    // 表示されている = GameObjectがアクティブかつコンポーネントが有効
    static bool IsGraphicShown(Graphic graphic) => graphic.gameObject.activeSelf && graphic.enabled;

    // 文字が表示されている = 表示状態であり、かつ空でない文字列が入っている
    static bool IsTextShown(TMP_Text text) => IsGraphicShown(text) && !string.IsNullOrEmpty(text.text);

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
