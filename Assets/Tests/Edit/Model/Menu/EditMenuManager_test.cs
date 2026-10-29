using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

[TestFixture]
public class EditMenuManager_Test : InputTestFixture
{
    Keyboard _keyboard;
    EditInput _editInput;

    MissionDataAsset _missionDataAsset;
    EnemyDataAsset _enemyDataAsset;

    EditMenuManager _editMenuManager;
    EditCursorSystem _editCursorSystem;
    BattleSetupData _battleSetupData;

    public override void Setup()
    {
        base.Setup();

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _editInput = new EditInput();

        _enemyDataAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();

        //DifficultyEnemyPairsにNormal難易度で敵1体を紐づけ、Mission/Difficultyの選択フローを経由して
        //実際にInitializeHomeが生成するEnemyFrame要素からEnemyInformation画面へ到達できるようにする
        _missionDataAsset = ScriptableObject.CreateInstance<MissionDataAsset>();
        _missionDataAsset.Name = "TestMission";
        _missionDataAsset.DifficultyEnemyPairs = new List<DifficultyEnemyPair>
        {
            new DifficultyEnemyPair { difficulty = Difficulty.Normal, enemies = new List<EnemyDataAsset> { _enemyDataAsset } }
        };

        var characterDatabase = CreateLoadedCharacterDatabase();
        _battleSetupData = new BattleSetupData();
        _editMenuManager = new EditMenuManager(
            missionDatabase: CreateLoadedMissionDatabase(new List<MissionDataAsset> { _missionDataAsset }),
            characterDatabase: characterDatabase,
            editMemberManager: new EditMemberManager(characterDatabase),
            battleSetupData: _battleSetupData);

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
    public void MissionSelect画面でFireを押すとカーソル位置のMissionSelectElementがConfirmされDifficultySelect画面に遷移する()
    {
        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "初期カーソルが唯一のMissionSelectElementを指していないとこのテストの意味がないため");

        Press(_keyboard.enterKey);

        Assert.AreEqual(EditMenuType.DifficultySelect, _editMenuManager.SetupData.CurrentValue.MenuType);
    }

    [Test]
    public void HomeでEnemyFrameをConfirmするとEnemyInformation画面に遷移しBackIndexが0になる()
    {
        NavigateToHomeAndGetEnemyFrame().Confirmed();

        Assert.AreEqual(EditMenuType.EnemyInformation, _editMenuManager.SetupData.CurrentValue.MenuType);
        Assert.AreEqual(0, _editMenuManager.SetupData.CurrentValue.BackIndex);
        Assert.AreEqual(EditMenuType.EnemyInformation, _editCursorSystem.CurrentCursorType.CurrentValue);
    }

    [Test]
    public void EnemyInformation要素をConfirmするとIsSelectedInformationがTrueになる()
    {
        NavigateToHomeAndGetEnemyFrame().Confirmed();

        GetEnemyInformationElement().Confirmed();

        Assert.IsTrue(_editMenuManager.IsSelectedInformation.CurrentValue);
    }

    [Test]
    public void スクロールモード中にCancelを押すとIsSelectedInformationがFalseに戻りカーソルは動かない()
    {
        NavigateToHomeAndGetEnemyFrame().Confirmed();
        GetEnemyInformationElement().Confirmed();
        int cursorIndexBeforeCancel = _editCursorSystem.CursorIndex.CurrentValue;

        Press(_keyboard.escapeKey);

        Assert.IsFalse(_editMenuManager.IsSelectedInformation.CurrentValue);
        Assert.AreEqual(cursorIndexBeforeCancel, _editCursorSystem.CursorIndex.CurrentValue);
    }

    [Test]
    public void 非スクロールモード中にCancelを押すとカーソルがBackIndexへ移動する()
    {
        NavigateToHomeAndGetEnemyFrame().Confirmed();
        Assert.AreNotEqual(0, _editCursorSystem.CursorIndex.CurrentValue, "初期カーソルがすでにBack位置だとこのテストの意味がないため");

        Press(_keyboard.escapeKey);

        Assert.AreEqual(0, _editCursorSystem.CursorIndex.CurrentValue);
    }

    [Test]
    public void スクロールモード中に下キーを押すとScrollDirectionが1になりCancelで0に戻る()
    {
        NavigateToHomeAndGetEnemyFrame().Confirmed();
        GetEnemyInformationElement().Confirmed();

        Press(_keyboard.sKey);//Move Downにバインドされたキー
        Assert.AreEqual(1, _editCursorSystem.ScrollDirection.CurrentValue);

        //キーを離さずにCancelを押しても、スクロールモードを抜けた時点で0に戻る
        Press(_keyboard.escapeKey);
        Assert.AreEqual(0, _editCursorSystem.ScrollDirection.CurrentValue);
    }

    [Test]
    public void EnemyInformation画面を再訪問するとIsSelectedInformationがFalseにリセットされる()
    {
        var enemyFrameElement = NavigateToHomeAndGetEnemyFrame();
        enemyFrameElement.Confirmed();
        GetEnemyInformationElement().Confirmed();
        Assert.IsTrue(_editMenuManager.IsSelectedInformation.CurrentValue);

        enemyFrameElement.Confirmed();//同じ敵枠を再度Confirmし、InitializeEnemyInformationをやり直させる

        Assert.IsFalse(_editMenuManager.IsSelectedInformation.CurrentValue);
    }

    [Test]
    public void CharacterSelect画面はBack要素を持ちBackIndexが0になるべき()
    {
        NavigateToHomeAndGetCharacterFrame().Confirmed();

        Assert.AreEqual(EditMenuType.CharacterSelect, _editMenuManager.SetupData.CurrentValue.MenuType);
        Assert.AreEqual(0, _editMenuManager.SetupData.CurrentValue.BackIndex);
    }

    //自軍の枠がすべて空のままSubmitをConfirmしても、BattleSetupDataに味方が渡されない(ガードが実際に効く)
    [Test]
    public void Submit_自軍の枠がすべて空だとBattleSetupDataに味方が渡されない()
    {
        NavigateToHome();
        var playersBefore = _battleSetupData.Players;

        GetSubmitElement().Confirmed();

        Assert.AreSame(playersBefore, _battleSetupData.Players);
        Assert.AreEqual(0, _battleSetupData.Players.Count);
    }

    //自軍の枠がすべて空のままSubmitをConfirmしても、敵側もミッションもBattleSetupDataに渡されない(何も起きない)
    [Test]
    public void Submit_自軍の枠がすべて空だとBattleSetupDataに敵もミッションも渡されない()
    {
        NavigateToHome();
        var enemiesBefore = _battleSetupData.Enemies;

        GetSubmitElement().Confirmed();

        Assert.AreSame(enemiesBefore, _battleSetupData.Enemies);
        Assert.AreEqual(0, _battleSetupData.Enemies.Count);
        Assert.IsNull(_battleSetupData.Mission);
    }

    //自軍の枠がすべて空のままSubmitをConfirmしても、画面はHomeのまま遷移しない
    [Test]
    public void Submit_自軍の枠がすべて空だとHome画面のままになる()
    {
        NavigateToHome();

        GetSubmitElement().Confirmed();

        Assert.AreEqual(EditMenuType.Home, _editMenuManager.SetupData.CurrentValue.MenuType);
    }

    HomeElement GetSubmitElement()
        => _editMenuManager.HomeElements.CurrentValue.First(element => element._editMenuElementType == EditMenuElementType.Submit);

    //Mission/Difficultyの選択フローを経由して実際にInitializeHomeが生成したHomeElementのうち、
    //EnemyFrame(#71/#73のテストが必要とするもの)を返す
    HomeElement NavigateToHomeAndGetEnemyFrame()
    {
        NavigateToHome();
        return _editMenuManager.HomeElements.CurrentValue.First(element => element._editMenuElementType == EditMenuElementType.EnemyFrame);
    }

    HomeElement NavigateToHomeAndGetCharacterFrame()
    {
        NavigateToHome();
        return _editMenuManager.HomeElements.CurrentValue.First(element => element._editMenuElementType == EditMenuElementType.CharacterFrame);
    }

    void NavigateToHome()
    {
        _editMenuManager.MissionSelectElements.CurrentValue[0].Confirmed();
        _editMenuManager.DifficultySelectElements.CurrentValue
            .First(element => element._difficulty == Difficulty.Normal)
            .Confirmed();
    }

    EnemyInformationElement GetEnemyInformationElement()
        => _editMenuManager.EnemyInformationElements.CurrentValue.First(element => element._editMenuElementType == EditMenuElementType.EnemyInformation);

    //MissionDatabase/CharacterDatabaseはAddressablesの非同期ロードを経て初めて中身が埋まる設計のため、
    //単体テストではロード完了後の状態をリフレクションで直接再現する
    static MissionDatabase CreateLoadedMissionDatabase(List<MissionDataAsset> missions)
    {
        var missionDatabase = new MissionDatabase();

        var isLoadedField = typeof(MissionDatabase).GetField("_isLoadedMissions", BindingFlags.NonPublic | BindingFlags.Instance);
        var isLoaded = (ReactiveProperty<bool>)isLoadedField.GetValue(missionDatabase);
        isLoaded.Value = true;

        typeof(MissionDatabase).GetProperty(nameof(MissionDatabase.Missions)).SetValue(missionDatabase, missions);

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
}
