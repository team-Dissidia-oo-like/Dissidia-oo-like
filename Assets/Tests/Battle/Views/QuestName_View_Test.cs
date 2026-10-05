using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;

// QuestName_Viewは戦闘開始演出の冒頭に出すクエスト名を、BattleIntro_ViewModel.QuestNameから
// TMP_Textへ流し込むだけのView(表示・非表示のタイミングはTimelineのActivation Trackが持つ)。
// クエスト名が空(Edit画面を経由せず戦闘シーン単体でPlayした場合など)のときだけ、
// 空欄の枠が出ないよう自身を非アクティブにする。
// [Inject]が付くConstructは通常のpublicメソッドのため、VContainerを経由せず直接呼び出して検証する。
public class QuestName_View_Test
{
    List<Object> _created;

    GameObject _viewObject;
    QuestName_View _view;
    TMP_Text _questNameText;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _viewObject = Spawn(new GameObject(nameof(QuestName_View), typeof(RectTransform)));
        _view = _viewObject.AddComponent<QuestName_View>();

        _questNameText = Spawn(new GameObject("QuestNameText", typeof(RectTransform))).AddComponent<TextMeshProUGUI>();
        SetPrivateField(_view, "_questNameText", _questNameText);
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

    // クエスト名が設定されていれば、そのままテキストへ反映され、GameObjectはアクティブのまま残る
    [Test]
    public void Construct_クエスト名が設定されていればテキストへ反映されアクティブのまま()
    {
        _view.Construct(CreateViewModel("ゴブリン討伐"));

        Assert.AreEqual("ゴブリン討伐", _questNameText.text);
        Assert.IsTrue(_viewObject.activeSelf);
    }

    // ミッション自体が未設定(Edit画面を経由していない)の場合、クエスト名は空になるため自身を非アクティブにする
    [Test]
    public void Construct_ミッション未設定なら非アクティブになる()
    {
        _view.Construct(CreateViewModel(mission: null));

        Assert.IsFalse(_viewObject.activeSelf);
    }

    // ミッションはあるが名前が空文字(境界値)の場合も、空欄の枠が出ないよう非アクティブにする
    [Test]
    public void Construct_クエスト名が空文字なら非アクティブになる()
    {
        _view.Construct(CreateViewModel(""));

        Assert.IsFalse(_viewObject.activeSelf);
    }

    // ミッションのNameが未設定(null)の場合も、空文字と同様に非アクティブにする
    [Test]
    public void Construct_クエスト名がnullなら非アクティブになる()
    {
        _view.Construct(CreateViewModel(questName: null));

        Assert.IsFalse(_viewObject.activeSelf);
    }

    // 非アクティブにする分岐ではテキストへの書き込みを行わない(空文字で上書きして既存の表示を壊さない)
    [Test]
    public void Construct_非アクティブになる場合はテキストを書き換えない()
    {
        _questNameText.text = "変更前";

        _view.Construct(CreateViewModel(mission: null));

        Assert.AreEqual("変更前", _questNameText.text);
    }

    // 空白のみの名前は「空」ではない(string.IsNullOrEmptyの境界)ため、そのまま表示される
    [Test]
    public void Construct_空白のみの名前は空扱いにせずそのまま表示する()
    {
        _view.Construct(CreateViewModel(" "));

        Assert.AreEqual(" ", _questNameText.text);
        Assert.IsTrue(_viewObject.activeSelf);
    }

    // 日本語・記号・絵文字を含む名前も加工されずそのまま表示される(マルチバイト文字)
    [Test]
    public void Construct_マルチバイト文字を含む名前もそのまま表示される()
    {
        _view.Construct(CreateViewModel("第1章：始まりの森🌲"));

        Assert.AreEqual("第1章：始まりの森🌲", _questNameText.text);
    }

    // 指定した名前のミッションを持つBattleIntro_ViewModelを組み立てる
    BattleIntro_ViewModel CreateViewModel(string questName)
    {
        var mission = Spawn(ScriptableObject.CreateInstance<MissionDataAsset>());
        mission.Name = questName;
        return CreateViewModel(mission);
    }

    BattleIntro_ViewModel CreateViewModel(MissionDataAsset mission)
    {
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(new List<PlayerDataPositionPair>(), new List<EnemyDataPositionPair>());
        battleSetupData.SetMission(mission);

        return new BattleIntro_ViewModel(new BattleMemberManager(battleSetupData), new BattleIntroState(), battleSetupData);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        field.SetValue(target, value);
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
