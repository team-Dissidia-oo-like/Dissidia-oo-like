using NUnit.Framework;
using NSubstitute;
using R3;
using System.Collections.Generic;
using UnityEngine;
using System;

[TestFixture]
public class EditMenuManagerTests
{
    private EditMenuManager _target;

    // 依存オブジェクトのモック
    private EditCursorSystem _mockCursorSystem;
    private MissionManager _mockMissionManager;
    private EditMemberManager _mockMemberManager;
    
    // UI要素のイベントを発火させるためのSubject
    private Subject<MissionSelectElement> _onConfirmedMissionSubject;
    private Subject<DifficultySelectElement> _onConfirmedDifficultySubject;
    private Subject<HomeElement> _onConfirmedHomeSubject;
    private Subject<CharacterSelectElement> _onConfirmedCharacterSubject;
    private Subject<EnemyInformationElement> _onConfirmedEnemyInfoSubject;

    [SetUp]
    public void SetUp()
    {
        // 依存関係のセットアップ
        _mockCursorSystem = Substitute.For<EditCursorSystem>();
        _mockCursorSystem.CursorIndex.Returns(Observable.Return(0));
        _mockCursorSystem.CurrentCursorType.Returns(Observable.Return(EditMenuType.MissionSelect));

        _mockMissionManager = Substitute.For<MissionManager>();
        _mockMissionManager.Missions.Returns(Observable.Empty<List<MissionDataAsset>>());

        _mockMemberManager = Substitute.For<EditMemberManager>();
        _mockMemberManager.PlayerDatabase.Returns(Observable.Empty<List<PlayerDataAsset>>());
        
        // Element系のモックとSubject初期化
        _onConfirmedMissionSubject = new Subject<MissionSelectElement>();
        var missionSelectElement = Substitute.For<MissionSelectElement>();
        missionSelectElement.OnConfirmedFromMissionSelect.Returns(_onConfirmedMissionSubject);

        _onConfirmedDifficultySubject = new Subject<DifficultySelectElement>();
        var difficultySelectElement = Substitute.For<DifficultySelectElement>();
        difficultySelectElement.OnConfirmedFromDifficulty.Returns(_onConfirmedDifficultySubject);

        _onConfirmedHomeSubject = new Subject<HomeElement>();
        var homeElement = Substitute.For<HomeElement>();
        homeElement.OnConfirmedFromHome.Returns(_onConfirmedHomeSubject);

        _onConfirmedCharacterSubject = new Subject<CharacterSelectElement>();
        var characterSelectElement = Substitute.For<CharacterSelectElement>();
        characterSelectElement.OnConfirmedFromCharacterSelect.Returns(_onConfirmedCharacterSubject);

        _onConfirmedEnemyInfoSubject = new Subject<EnemyInformationElement>();
        var enemyInfoElement = Substitute.For<EnemyInformationElement>();
        enemyInfoElement.OnConfirmedFromEnemyInformation.Returns(_onConfirmedEnemyInfoSubject);

        // テスト対象のインスタンス化
        _target = new EditMenuManager(
            _mockCursorSystem, _mockMissionManager, _mockMemberManager,
            missionSelectElement, difficultySelectElement, homeElement,
            characterSelectElement, enemyInfoElement
        );
    }

    [TearDown]
    public void TearDown()
    {
        _onConfirmedMissionSubject.Dispose();
        _onConfirmedDifficultySubject.Dispose();
        _onConfirmedHomeSubject.Dispose();
        _onConfirmedCharacterSubject.Dispose();
        _onConfirmedEnemyInfoSubject.Dispose();
    }

    #region 1. 画面遷移・履歴スタック検証

    [Test]
    public void OnConfirmedMissionSelect_StateUnderTest_TransitionsToDifficultySelectAndBackups()
    {
        // Arrange
        var setupDataList = new List<CursorSetupData>();
        using var subscription = _target.SetupData.Subscribe(data => setupDataList.Add(data));

        var testMissionData = ScriptableObject.CreateInstance<MissionDataAsset>();
        var dummyMissionElement = new MissionSelectElement { _missionData = testMissionData, _menuType = EditMenuType.MissionSelect, _instanceIndex = 0 };

        // Act
        _onConfirmedMissionSubject.OnNext(dummyMissionElement);

        // Assert
        var lastSetupData = setupDataList[^1]; // 最新の通知を取得
        Assert.That(lastSetupData.MenuType, Is.EqualTo(EditMenuType.DifficultySelect), "DifficultySelectに遷移していること");
        Assert.That(lastSetupData.InitialIndex, Is.EqualTo(1), "InitialIndexがデフォルトの1であること");
    }

    [Test]
    public void OnBack_EmptyStack_DoesNotThrowException()
    {
        // Arrange
        // (スタックは初期状態で空)
        var dummyElement = new DifficultySelectElement { _editMenuElementType = EditMenuElementType.Back };

        // Act & Assert
        // 例外が発生せずに処理が完了することを確認
        Assert.DoesNotThrow(() => 
        {
            _onConfirmedDifficultySubject.OnNext(dummyElement);
        }, "スタックが空の状態で戻る操作をしてもクラッシュしないこと");
    }

    #endregion

    #region 2. メニュー要素の初期化検証

    [Test]
    public void InitializeDifficulty_OnInstantiation_BuildsElementsCorrectly()
    {
        // Arrange & Act (コンストラクタで既に呼ばれている)
        var elements = _target.MenuElements.CurrentValue.difficultySelectElements;

        // Assert
        Assert.That(elements.Count, Is.GreaterThan(0));
        Assert.That(elements[0]._editMenuElementType, Is.EqualTo(EditMenuElementType.Back), "先頭要素はBackであること");
        Assert.That(elements[0]._instanceIndex, Is.EqualTo(0));
        
        // Enumの数分生成されているか確認
        int expectedCount = Enum.GetValues(typeof(Difficulty)).Length + 1; // Enumの数 + Back要素
        Assert.That(elements.Count, Is.EqualTo(expectedCount), "Difficultyの全要素＋Backが生成されていること");
    }

    #endregion

    #region 3. データの更新・保持検証

    [Test]
    public void SetPlayer_ValidIndex_UpdatesHomeElementAndNotifies()
    {
        // Arrange
        // HomeElementリストを疑似的に初期化しておく
        _target.MenuElements.Value.homeElements = new List<HomeElement>
        {
            new HomeElement { _instanceIndex = 1, _editMenuElementType = EditMenuElementType.CharacterFream }
        };
        
        var notifyCount = 0;
        using var sub = _target.MenuElements.Skip(1).Subscribe(_ => notifyCount++); // 初期値以降を監視

        var testPlayerData = ScriptableObject.CreateInstance<PlayerDataAsset>();
        var dummyCharacterElement = new CharacterSelectElement { _playerData = testPlayerData };
        
        // （本来はHomeからCharacterSelectへの遷移を踏むが、今回は内部状態を直接準備して確認）
        var reflectionTarget = typeof(EditMenuManager).GetField("_selectedIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        reflectionTarget.SetValue(_target, 1);

        // Act
        _onConfirmedCharacterSubject.OnNext(dummyCharacterElement);

        // Assert
        var updatedElement = _target.MenuElements.Value.homeElements[0];
        Assert.That(updatedElement._playerDataAsset, Is.EqualTo(testPlayerData), "プレイヤーデータが正しくセットされていること");
        Assert.That(notifyCount, Is.EqualTo(1), "ForceNotifyによりストリームが1回発火していること");
    }

    [Test]
    public void SetPlayer_InvalidIndex_ThrowsNullReferenceException_Warning()
    {
        // Arrange
        // 要素が空（Homeが初期化されていない状態）
        _target.MenuElements.Value.homeElements = new List<HomeElement>(); 
        var dummyCharacterElement = new CharacterSelectElement { _playerData = null };

        // Act & Assert
        // 開発者にバグ（nullチェック漏れ）の存在を明示するためのテスト
        Assert.Throws<NullReferenceException>(() =>
        {
            _onConfirmedCharacterSubject.OnNext(dummyCharacterElement);
        }, "【バグ検知】存在しないIndexを参照した際、FirstOrDefaultがnullを返しNREでクラッシュする実装になっています。実装側にnullチェックの追加が必要です。");
    }

    #endregion

    #region 4. イベント・ストリームの発火検証

    [Test]
    public void Submited_OnSubmitElementConfirmed_FiresSubmitedStream()
    {
        // Arrange
        var testPlayers = new List<PlayerDataAsset>();
        var reactivePlayers = new ReactiveProperty<List<PlayerDataAsset>>(testPlayers);
        _mockMemberManager.Players.Returns(reactivePlayers);

        bool isFired = false;
        using var sub = _target.Submited.Subscribe(players => 
        {
            isFired = true;
            Assert.That(players, Is.EqualTo(testPlayers), "MemberManagerのCurrentValueが送信されていること");
        });

        var submitElement = new HomeElement { _editMenuElementType = EditMenuElementType.Submit };

        // Act
        _onConfirmedHomeSubject.OnNext(submitElement);

        // Assert
        Assert.That(isFired, Is.True, "Submitedストリームが発火したこと");
    }

    [Test]
    public void IsSelectedInformation_OnEnemyInfoConfirmed_ChangesToTrue()
    {
        // Arrange
        var dummyEnemyElement = new EnemyInformationElement { _editMenuElementType = EditMenuElementType.EnemyInformation };
        
        // 初期値はfalseのはず
        Assert.That(_target.IsSelectedInformation.CurrentValue, Is.False);

        // Act
        _onConfirmedEnemyInfoSubject.OnNext(dummyEnemyElement);

        // Assert
        Assert.That(_target.IsSelectedInformation.CurrentValue, Is.True, "IsSelectedInformationフラグがTrueに切り替わること");
    }

    #endregion
}