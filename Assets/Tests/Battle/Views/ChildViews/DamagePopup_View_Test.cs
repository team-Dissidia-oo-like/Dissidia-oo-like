using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;

// DamagePopup_ViewはSetup後、_displaySeconds経過後にDOVirtual.DelayedCall経由で自壊する(onDisappeared呼び出し+Destroy)。
// このプロジェクトのEditModeテストはUnityのUpdateループを進行させる仕組み(PlayModeテスト)を持たないため、
// 自壊タイミングやジャンプ演出(DOJumpAnchorPos)の再生完了そのものは検証できない。
// ここではSetup呼び出し直後に同期的に確定する範囲(テキスト反映・例外の有無)のみを検証する。
public class DamagePopup_View_Test
{
    List<Object> _created;

    GameObject _viewObject;
    DamagePopup_View _view;
    TextMeshProUGUI _damageText;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _viewObject = Spawn(new GameObject("DamagePopup_View", typeof(RectTransform)));
        _view = _viewObject.AddComponent<DamagePopup_View>();

        _damageText = Spawn(new GameObject("DamageText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();

        SetPrivateField(_view, "_damageText", _damageText);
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

    // デフォルトのフォーマット({0})では、ダメージ数値がそのままテキストに反映される
    [Test]
    public void Setup_デフォルトフォーマットでダメージ数値がそのまま表示される()
    {
        SetPrivateField(_view, "_textFormat", "{0}");

        _view.Setup(42);

        Assert.AreEqual("42", _damageText.text);
    }

    // 終了時合計ダメージ表示用のような複数行フォーマットを設定した場合、{0}の位置にダメージ数値が展開される
    [Test]
    public void Setup_カスタムフォーマットが適用される()
    {
        SetPrivateField(_view, "_textFormat", "Total Damage\n{0}");

        _view.Setup(999);

        Assert.AreEqual("Total Damage\n999", _damageText.text);
    }

    // ダメージ0(境界値)でも例外を投げず、そのまま"0"がテキストに反映される
    [Test]
    public void Setup_ダメージ0でも正しく表示される()
    {
        SetPrivateField(_view, "_textFormat", "{0}");

        Assert.DoesNotThrow(() => _view.Setup(0));
        Assert.AreEqual("0", _damageText.text);
    }

    // onDisappearedはオプション引数のため、渡さなくても(null)Setup呼び出し自体は例外を投げない
    [Test]
    public void Setup_onDisappearedを渡さなくても例外を投げない()
    {
        Assert.DoesNotThrow(() => _view.Setup(10));
    }

    // _playJumpAnimationがtrue(単発ヒット用プレハブ相当)の場合でも、DOJumpAnchorPosの登録自体は例外を投げない
    [Test]
    public void Setup_JumpAnimation有効でも例外を投げない()
    {
        SetPrivateField(_view, "_playJumpAnimation", true);

        Assert.DoesNotThrow(() => _view.Setup(10));
    }

    // _playJumpAnimationがfalse(終了時合計ダメージ用プレハブ相当)の場合、ジャンプ演出を再生せず例外も投げない
    [Test]
    public void Setup_JumpAnimation無効でも例外を投げない()
    {
        SetPrivateField(_view, "_playJumpAnimation", false);

        Assert.DoesNotThrow(() => _view.Setup(10));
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
