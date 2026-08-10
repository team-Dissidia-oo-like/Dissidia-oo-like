using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

[TestFixture]
public class EditMenuManager_Test : InputTestFixture
{
    Keyboard _keyboard;
    EditInput _editInput;

    MissionSelectElement _missionSelectElement;
    DifficultySelectElement _difficultySelectElement;
    HomeElement _homeElement;
    CharacterSelectElement _characterSelectElement;
    EnemyInformationElement _enemyInformationElement;

    EditMenuManager _editMenuManager;
    EditCursorSystem _editCursorSystem;

    EnemyDataAsset _enemyDataAsset;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _editInput = new EditInput();

        _enemyDataAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();

        //Homeでの EnemyFrame Confirm を直接発火させ、Mission/Difficultyの選択フローを経由せずに
        //EnemyInformation画面へ到達する(#71のテスト対象はここより深い部分のため)
        _missionSelectElement = new MissionSelectElement(missionDataAsset: null, index: 0, editMenuElementType: EditMenuElementType.MissionFrame);
        _difficultySelectElement = new DifficultySelectElement(difficulty: Difficulty.None, index: 0, editMenuElementType: EditMenuElementType.Back);
        _homeElement = new HomeElement(editMenuElementType: EditMenuElementType.EnemyFrame, index: 4, enemyDataAsset: _enemyDataAsset);
        _characterSelectElement = new CharacterSelectElement(editMenuElementType: EditMenuElementType.Character, index: 0);
        _enemyInformationElement = new EnemyInformationElement(editMenuElementType: EditMenuElementType.EnemyInformation, index: 1, enemyDataAsset: _enemyDataAsset);

        _editMenuManager = new EditMenuManager(
            missionDatabase: CreateLoadedMissionDatabase(),
            editMemberManager: CreateEditMemberManager(CreateLoadedCharacterDatabase()),
            missionSelectElement: _missionSelectElement,
            difficultySelectElement: _difficultySelectElement,
            homeElement: _homeElement,
            characterSelectElement: _characterSelectElement,
            enemyInformationElement: _enemyInformationElement);

        _editCursorSystem = new EditCursorSystem(_editInput, _editMenuManager);
    }

    public override void TearDown()
    {
        _editInput?.Dispose();
        base.TearDown();
    }

    [Test]
    public void MissionSelect画面はBack要素が無いためBackIndexが負になる()
    {
        Assert.AreEqual(EditMenuType.MissionSelect, _editMenuManager.SetupData.CurrentValue.MenuType);
        Assert.Less(_editMenuManager.SetupData.CurrentValue.BackIndex, 0);
    }

    [Test]
    public void HomeでEnemyFrameをConfirmするとEnemyInformation画面に遷移しBackIndexが0になる()
    {
        _homeElement.Confirmed();

        Assert.AreEqual(EditMenuType.EnemyInformation, _editMenuManager.SetupData.CurrentValue.MenuType);
        Assert.AreEqual(0, _editMenuManager.SetupData.CurrentValue.BackIndex);
        Assert.AreEqual(EditMenuType.EnemyInformation, _editCursorSystem.CurrentCursorType.CurrentValue);
    }

    [Test]
    public void EnemyInformation要素をConfirmするとIsSelectedInformationがTrueになる()
    {
        _homeElement.Confirmed();

        _enemyInformationElement.Confirmed();

        Assert.IsTrue(_editMenuManager.IsSelectedInformation.CurrentValue);
    }

    [Test]
    public void スクロールモード中にCancelを押すとIsSelectedInformationがFalseに戻りカーソルは動かない()
    {
        _homeElement.Confirmed();
        _enemyInformationElement.Confirmed();
        int cursorIndexBeforeCancel = _editCursorSystem.CursorIndex.CurrentValue;

        Press(_keyboard.escapeKey);

        Assert.IsFalse(_editMenuManager.IsSelectedInformation.CurrentValue);
        Assert.AreEqual(cursorIndexBeforeCancel, _editCursorSystem.CursorIndex.CurrentValue);
    }

    [Test]
    public void 非スクロールモード中にCancelを押すとカーソルがBackIndexへ移動する()
    {
        _homeElement.Confirmed();
        Assert.AreNotEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "初期カーソルがすでにBack位置だとこのテストの意味がないため");

        Press(_keyboard.escapeKey);

        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue);
    }

    [Test]
    public void スクロールモード中に下キーを押すとScrollDirectionが1になりCancelで0に戻る()
    {
        _homeElement.Confirmed();
        _enemyInformationElement.Confirmed();

        Press(_keyboard.sKey);//Move Downにバインドされたキー
        Assert.AreEqual(1, _editCursorSystem.ScrollDirection.CurrentValue);

        //キーを離さずにCancelを押しても、スクロールモードを抜けた時点で0に戻る
        Press(_keyboard.escapeKey);
        Assert.AreEqual(0, _editCursorSystem.ScrollDirection.CurrentValue);
    }

    [Test]
    public void EnemyInformation画面を再訪問するとIsSelectedInformationがFalseにリセットされる()
    {
        _homeElement.Confirmed();
        _enemyInformationElement.Confirmed();
        Assert.IsTrue(_editMenuManager.IsSelectedInformation.CurrentValue);

        _homeElement.Confirmed();//同じ敵枠を再度Confirmし、InitializeEnemyInformationをやり直させる

        Assert.IsFalse(_editMenuManager.IsSelectedInformation.CurrentValue);
    }

    [Test]
    public void CharacterSelect画面はBack要素が無いためBackIndexが負になる_既知の不具合()
    {
        //#73で追跡中の既知不具合。InitializeCharacterSelect()がindex0をBackではなくCharacterとして生成しているため、
        //BackIndexForは動的探索の結果として-1を返す(=このCancelは何もしない)。ここでは悪化していないことを確認する
        var homeElementToCharacterSelect = new HomeElement(editMenuElementType: EditMenuElementType.CharacterFrame, index: 1);
        var editMenuManager = new EditMenuManager(
            missionDatabase: CreateLoadedMissionDatabase(),
            editMemberManager: CreateEditMemberManager(CreateLoadedCharacterDatabase()),
            missionSelectElement: new MissionSelectElement(missionDataAsset: null, index: 0, editMenuElementType: EditMenuElementType.MissionFrame),
            difficultySelectElement: new DifficultySelectElement(difficulty: Difficulty.None, index: 0, editMenuElementType: EditMenuElementType.Back),
            homeElement: homeElementToCharacterSelect,
            characterSelectElement: new CharacterSelectElement(editMenuElementType: EditMenuElementType.Character, index: 0),
            enemyInformationElement: new EnemyInformationElement(editMenuElementType: EditMenuElementType.EnemyInformation, index: 1));

        homeElementToCharacterSelect.Confirmed();

        Assert.AreEqual(EditMenuType.CharacterSelect, editMenuManager.SetupData.CurrentValue.MenuType);
        Assert.Less(editMenuManager.SetupData.CurrentValue.BackIndex, 0);
    }

    //MissionDatabase/CharacterDatabaseはAddressablesの非同期ロードを経て初めて中身が埋まる設計のため、
    //単体テストではロード完了後の状態をリフレクションで直接再現する
    static MissionDatabase CreateLoadedMissionDatabase()
    {
        var missionDatabase = new MissionDatabase();

        var isLoadedField = typeof(MissionDatabase).GetField("_isLoadedMissions", BindingFlags.NonPublic | BindingFlags.Instance);
        var isLoaded = (ReactiveProperty<bool>)isLoadedField.GetValue(missionDatabase);
        isLoaded.Value = true;

        typeof(MissionDatabase).GetProperty(nameof(MissionDatabase.Missions)).SetValue(missionDatabase, new List<MissionDataAsset>());

        return missionDatabase;
    }

    static CharacterDatabase CreateLoadedCharacterDatabase()
    {
        var characterDatabase = new CharacterDatabase();

        var isLoadedField = typeof(CharacterDatabase).GetField("_isLoadedPlayers", BindingFlags.NonPublic | BindingFlags.Instance);
        var isLoaded = (ReactiveProperty<bool>)isLoadedField.GetValue(characterDatabase);
        isLoaded.Value = true;

        typeof(CharacterDatabase).GetProperty(nameof(CharacterDatabase.PlayerDataAssets)).SetValue(characterDatabase, new List<PlayerDataAsset>());

        return characterDatabase;
    }

    //EditMenuManagerとEditMemberManagerはコンストラクタが互いを要求し合う循環依存になっており、
    //どちらも相手なしには生成できない(#73に追加報告予定の既知不具合)。
    //EditMemberManager単体を得るためだけに、HomeElementsだけ動く最小限のダミーEditMenuManagerで依存を断ち切る
    static EditMemberManager CreateEditMemberManager(CharacterDatabase characterDatabase)
    {
        var dummyEditMenuManager = (EditMenuManager)FormatterServices.GetUninitializedObject(typeof(EditMenuManager));

        var homeElementsField = typeof(EditMenuManager).GetField("_homeElements", BindingFlags.NonPublic | BindingFlags.Instance);
        homeElementsField.SetValue(dummyEditMenuManager, new ReactiveProperty<List<HomeElement>>(new List<HomeElement>()));

        return new EditMemberManager(dummyEditMenuManager, characterDatabase);
    }
}
