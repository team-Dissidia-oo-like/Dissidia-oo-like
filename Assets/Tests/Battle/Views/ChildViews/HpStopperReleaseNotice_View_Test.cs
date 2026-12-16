using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;

// HpStopperReleaseNotice_ViewはSetupでメッセージをTMP_Textへ反映するだけの単純なView。
// [SerializeField]のprivateフィールドはInspector相当の値としてリフレクション経由で注入する。
public class HpStopperReleaseNotice_View_Test
{
    List<Object> _created;

    GameObject _viewObject;
    HpStopperReleaseNotice_View _view;
    TMP_Text _messageText;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _viewObject = Spawn(new GameObject("HpStopperReleaseNotice_View", typeof(RectTransform)));
        _view = _viewObject.AddComponent<HpStopperReleaseNotice_View>();

        _messageText = Spawn(new GameObject("MessageText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();
        SetPrivateField(_view, "_messageText", _messageText);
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

    // Setupで渡したメッセージがそのままテキストへ反映される
    [Test]
    public void Setup_メッセージがそのまま表示される()
    {
        _view.Setup("HPストッパーが解除された！");

        Assert.AreEqual("HPストッパーが解除された！", _messageText.text);
    }

    // 空文字列を渡した場合も例外を投げず、空文字列がそのまま反映される(境界値)
    [Test]
    public void Setup_空文字列でも例外を投げず反映される()
    {
        Assert.DoesNotThrow(() => _view.Setup(""));
        Assert.AreEqual("", _messageText.text);
    }

    // 同じViewに対してSetupを2回呼んだ場合、最新のメッセージで上書きされる
    [Test]
    public void Setup_二回呼ぶと最新のメッセージで上書きされる()
    {
        _view.Setup("1回目");
        _view.Setup("2回目");

        Assert.AreEqual("2回目", _messageText.text);
    }

    // 改行を含む複数行メッセージもそのまま反映される
    [Test]
    public void Setup_改行を含むメッセージもそのまま反映される()
    {
        _view.Setup("1行目\n2行目");

        Assert.AreEqual("1行目\n2行目", _messageText.text);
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
