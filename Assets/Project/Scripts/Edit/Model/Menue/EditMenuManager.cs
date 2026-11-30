using UnityEngine;
using UnityEngine.SceneManagement;
using R3;
using System.Collections.Generic;
using System;
using System.Linq;

public class EditMenuManager
{
    public EditMenuManager(
        MissionDatabase missionDatabase,
        EditMemberManager editMemberManager,
        BattleSetupData battleSetupData)
    {
        _editMemberManager = editMemberManager;
        _battleSetupData = battleSetupData;

        editMemberManager.PlayerDatabase.Subscribe(playerDataAssets => InitializeCharacterSelect(playerDataAssets));

        //HomeElementsの持ち主はこちらなので、変化をEditMemberManagerへ能動的に伝える(逆方向の購読は循環依存になるため避ける)
        _homeElements.Subscribe(homeElements => editMemberManager.RecalculateMembers(homeElements));

        missionDatabase.IsLoadedMissions.Subscribe(isLoaded =>
        {
            if(isLoaded) InitializeMissionSelect(missionDatabase.Missions);
        });

        InitializeDifficulty();
    }
    readonly EditMemberManager _editMemberManager;
    readonly BattleSetupData _battleSetupData;

    MissionDataAsset _currentMission;
    int _selectedIndex;
    Stack<CursorSetupData> _cache = new Stack<CursorSetupData>();

    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;

    readonly ReactiveProperty<List<MissionSelectElement>> _missionSelectElements = new(new List<MissionSelectElement>());
    public ReadOnlyReactiveProperty<List<MissionSelectElement>> MissionSelectElements => _missionSelectElements;
    readonly ReactiveProperty<List<DifficultySelectElement>> _difficultySelectElements = new(new List<DifficultySelectElement>());
    public ReadOnlyReactiveProperty<List<DifficultySelectElement>> DifficultySelectElements => _difficultySelectElements;
    readonly ReactiveProperty<List<HomeElement>> _homeElements = new(new List<HomeElement>());
    public ReadOnlyReactiveProperty<List<HomeElement>> HomeElements => _homeElements;
    readonly ReactiveProperty<List<CharacterSelectElement>> _characterSelectElements = new(new List<CharacterSelectElement>());
    public ReadOnlyReactiveProperty<List<CharacterSelectElement>> CharacterSelectElements => _characterSelectElements;
    readonly ReactiveProperty<List<EnemyInformationElement>> _enemyInformationElements = new(new List<EnemyInformationElement>());
    public ReadOnlyReactiveProperty<List<EnemyInformationElement>> EnemyInformationElements => _enemyInformationElements;

    readonly ReactiveProperty<bool> _isSelectedInformation = new(false);
    public ReadOnlyReactiveProperty<bool> IsSelectedInformation => _isSelectedInformation;

    // 確定が受け付けられたとき流す(Backの確定も含む)
    readonly Subject<Unit> _onConfirmed = new();
    public Observable<Unit> OnConfirmed => _onConfirmed;

    //Cancel押下時の判断はEditCursorSystem側の責務なので、フラグの書き換えだけをここで受け付ける
    public void ExitScrollMode()
    {
        if(_isSelectedInformation.Value) _isSelectedInformation.Value = false;
    }

    //DIで注入したインスタンスと実際に画面に並ぶインスタンスが別物になってしまうため、
    //各Initializeで生成した実インスタンスへその場で確定通知を購読する。
    //再生成のたびに古い購読が残らないよう、型ごとにCompositeDisposableを張り直す。
    CompositeDisposable _missionSelectConfirmSubscriptions = new();
    CompositeDisposable _difficultySelectConfirmSubscriptions = new();
    CompositeDisposable _homeConfirmSubscriptions = new();
    CompositeDisposable _characterSelectConfirmSubscriptions = new();
    CompositeDisposable _enemyInformationConfirmSubscriptions = new();

    void ChangeMenuType(EditMenuType menuType, int initialIndex = 1)
    {
        int maxIndex = MaxIndex(menuType);
        int backIndex = BackIndexFor(menuType);

        _setupData.Value = new CursorSetupData(menuType, initialIndex, maxIndex, backIndex);
    }
    int MaxIndex(EditMenuType menuType)
    {
        int maxIndex = -1;
        switch (menuType)
        {
            case EditMenuType.MissionSelect:
                maxIndex = _missionSelectElements.CurrentValue.Count - 1;
            break;

            case EditMenuType.DifficultySelect:
                maxIndex = _difficultySelectElements.CurrentValue.Count - 1;
            break;

            case EditMenuType.Home:
                maxIndex = _homeElements.CurrentValue.Count - 1;
            break;

            case EditMenuType.CharacterSelect:
                maxIndex = _characterSelectElements.CurrentValue.Count - 1;
            break;

            case EditMenuType.EnemyInformation:
                maxIndex = _enemyInformationElements.CurrentValue.Count - 1;
            break;

            default:
                Debug.LogError("存在しないMenuTypeを引きました");
            break;
        }
        return maxIndex;
    }
    int BackIndexFor(EditMenuType menuType) => menuType switch
    {
        EditMenuType.MissionSelect => FindBackIndex(_missionSelectElements.CurrentValue),
        EditMenuType.DifficultySelect => FindBackIndex(_difficultySelectElements.CurrentValue),
        EditMenuType.Home => FindBackIndex(_homeElements.CurrentValue),
        EditMenuType.CharacterSelect => FindBackIndex(_characterSelectElements.CurrentValue),
        EditMenuType.EnemyInformation => FindBackIndex(_enemyInformationElements.CurrentValue),
        _ => -1
    };
    int FindBackIndex<T>(List<T> elements) where T : IEditMenuElement
    {
        foreach (T element in elements)
        {
            if(element._editMenuElementType == EditMenuElementType.Back) return element._instanceIndex;
        }
        return -1;
    }
    void OnBack()
    {
        if(_cache.TryPop(out var result)) _setupData.Value = result;
    }
    void Backup(EditMenuType menuType, int instanceIndex) => _cache.Push(new(menuType, instanceIndex, MaxIndex(menuType), BackIndexFor(menuType)));


    void InitializeMissionSelect(List<MissionDataAsset> missionDataAssets)
    {
        var missionSelectElements = new List<MissionSelectElement>();

        int i = 0;
        foreach(MissionDataAsset missionDataAsset in missionDataAssets)
        {
            missionSelectElements.Add(new MissionSelectElement(
                missionDataAsset: missionDataAsset,
                editMenuElementType: EditMenuElementType.MissionFrame,
                index: i));
            i++;
        }

        _missionSelectConfirmSubscriptions.Dispose();
        _missionSelectConfirmSubscriptions = new CompositeDisposable();
        foreach(MissionSelectElement element in missionSelectElements)
        {
            element.OnConfirmedFromMissionSelect.Subscribe(OnMissionSelectConfirmed).AddTo(_missionSelectConfirmSubscriptions);
        }

        _missionSelectElements.Value = missionSelectElements;

        //MissionSelectの要素が確定したら、その要素に合わせたコンテキストをCursorSystemに渡す。
        //メソッドではChangeと言っているが、ここで呼んでいる時だけはCursorSystemのイニシャライズに近いことをやっている。
        ChangeMenuType(EditMenuType.MissionSelect, 0);//初回だけInitialIndexを0から開始する
    }
    void OnMissionSelectConfirmed(MissionSelectElement missionSelect)
    {
        _onConfirmed.OnNext(Unit.Default);
        _currentMission = missionSelect._missionData;
        Backup(missionSelect._menuType, missionSelect._instanceIndex);
        ChangeMenuType(EditMenuType.DifficultySelect);
    }

    void InitializeDifficulty()
    {

        int i = 0;
        var difficultySelectElements = new List<DifficultySelectElement> { new DifficultySelectElement(
            difficulty: Difficulty.None,
            index: i,
            editMenuElementType: EditMenuElementType.Back) };

        foreach(Difficulty difficulty in (Difficulty[])Enum.GetValues(typeof(Difficulty)))
        {
            if(difficulty == Difficulty.None) continue;

            i++;
            difficultySelectElements.Add(new DifficultySelectElement(
                difficulty: difficulty,
                index:i,
                editMenuElementType: EditMenuElementType.MissionDifficulty));
        }

        _difficultySelectConfirmSubscriptions.Dispose();
        _difficultySelectConfirmSubscriptions = new CompositeDisposable();
        foreach(DifficultySelectElement element in difficultySelectElements)
        {
            element.OnConfirmedFromDifficulty.Subscribe(OnDifficultySelectConfirmed).AddTo(_difficultySelectConfirmSubscriptions);
        }

        _difficultySelectElements.Value = difficultySelectElements;
    }
    void OnDifficultySelectConfirmed(DifficultySelectElement confirmedDifficulty)
    {
        _onConfirmed.OnNext(Unit.Default);
        if(confirmedDifficulty._editMenuElementType == EditMenuElementType.Back) OnBack();
        else
        {
            InitializeHome(_currentMission.DifficultyEnemyPairs, confirmedDifficulty._difficulty);
            Backup(confirmedDifficulty._menuType, confirmedDifficulty._instanceIndex);
            ChangeMenuType(EditMenuType.Home);
        }
    }

    void InitializeHome(List<DifficultyEnemyPair> difficultyEnemyPairs, Difficulty difficulty)
    {
        var selectedDifficulty = difficultyEnemyPairs?.FirstOrDefault(dep => dep.difficulty == difficulty);

        var homeElements = new List<HomeElement>
        {
            new HomeElement(editMenuElementType: EditMenuElementType.Back, index: 0),

            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFrame, index: 1),
            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFrame, index: 2),
            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFrame, index: 3)
        };

        int i = 4;
        if(selectedDifficulty != null && selectedDifficulty?.enemies != null)
        {
            foreach(EnemyDataAsset enemyDataAsset in selectedDifficulty?.enemies)
            {
                homeElements.Add(new HomeElement(
                    editMenuElementType: EditMenuElementType.EnemyFrame,
                    index: i,
                    enemyDataAsset: enemyDataAsset));
                i++;
            }
        }
        else Debug.LogError("selectedDifficulty もしくは selectedDifficulty?.enemies が null です");

        homeElements.Add(new HomeElement(editMenuElementType: EditMenuElementType.Submit, index: i));

        _homeConfirmSubscriptions.Dispose();
        _homeConfirmSubscriptions = new CompositeDisposable();
        foreach(HomeElement element in homeElements)
        {
            element.OnConfirmedFromHome.Subscribe(OnHomeConfirmed).AddTo(_homeConfirmSubscriptions);
        }

        _homeElements.Value = homeElements;
    }
    void OnHomeConfirmed(HomeElement confirmedHomeElement)
    {
        if(confirmedHomeElement._editMenuElementType == EditMenuElementType.Back)
        {
            _onConfirmed.OnNext(Unit.Default);
            OnBack();
            return;
        }

        Backup(confirmedHomeElement._menuType, confirmedHomeElement._instanceIndex);

        switch (confirmedHomeElement._editMenuElementType)
        {
            case EditMenuElementType.CharacterFrame:
                _onConfirmed.OnNext(Unit.Default);
                _selectedIndex = confirmedHomeElement._instanceIndex;
                InitializeCharacterSelect(_editMemberManager.PlayerDatabase.CurrentValue);
                ChangeMenuType(EditMenuType.CharacterSelect);
            break;

            case EditMenuElementType.EnemyFrame:
                _onConfirmed.OnNext(Unit.Default);
                _selectedIndex = confirmedHomeElement._instanceIndex;
                InitializeEnemyInformation(confirmedHomeElement._enemyDataAsset);
                ChangeMenuType(EditMenuType.EnemyInformation);
            break;

            case EditMenuElementType.Submit:
                // 空の枠は出撃メンバーから外す。1人も選ばれていなければ出撃しない
                var sortiePlayerMembers = _editMemberManager.CreateSortiePlayerMembers();
                if(sortiePlayerMembers.Count == 0) return;
                _onConfirmed.OnNext(Unit.Default);
                _battleSetupData.Set(sortiePlayerMembers, _editMemberManager.EnemyMembers.CurrentValue);
                _battleSetupData.SetMission(_currentMission);
                SceneManager.LoadSceneAsync(_currentMission.BattleSceneName, LoadSceneMode.Single);
            break;

            default:
                Debug.LogError("存在しないEnumを引きました");
            return;
        }
    }

    void InitializeCharacterSelect(List<PlayerDataAsset> playerDataAssets)
    {
        List<PlayerDataPositionPair> currentMembers = _editMemberManager.PlayerMembers.CurrentValue;
        //_selectedIndexはHome画面の_instanceIndex(自軍枠は1〜3)であり、PlayerMembersの_position(0始まりの並び順)とは番号の意味が違う。
        //そのため今編集中のSlotの割り当ては、OnCharacterSelectConfirmedと同じくHomeElementsから_instanceIndexで引く(ticket-396)
        PlayerDataAsset currentSlotPlayer = _homeElements.Value?.FirstOrDefault(element => element._instanceIndex == _selectedIndex)?._playerDataAsset;

        var characterSelectElements = new List<CharacterSelectElement>
        {new CharacterSelectElement(editMenuElementType: EditMenuElementType.Back, index: 0)};

        int i = 0;
        foreach(PlayerDataAsset playerDataAsset in playerDataAssets)
        {
            i++;
            //自分が今編集中のSlotの現在の割り当ては除外し、それ以外のSlotが選んでいるものだけを選択不可にする
            bool isAlreadySelected = playerDataAsset != currentSlotPlayer
                && currentMembers.Any(pair => pair._playerData == playerDataAsset);

            characterSelectElements.Add(
                new CharacterSelectElement(editMenuElementType: EditMenuElementType.Character, index: i, playerDataAsset: playerDataAsset, isAlreadySelected: isAlreadySelected)
            );
        }

        _characterSelectConfirmSubscriptions.Dispose();
        _characterSelectConfirmSubscriptions = new CompositeDisposable();
        foreach(CharacterSelectElement element in characterSelectElements)
        {
            element.OnConfirmedFromCharacterSelect.Subscribe(OnCharacterSelectConfirmed).AddTo(_characterSelectConfirmSubscriptions);
        }

        _characterSelectElements.Value = characterSelectElements;
    }
    void OnCharacterSelectConfirmed(CharacterSelectElement confirmedCharacterSelect)
    {
        if(confirmedCharacterSelect._editMenuElementType == EditMenuElementType.Back)
        {
            _onConfirmed.OnNext(Unit.Default);
            OnBack();
            return;
        }

        if(confirmedCharacterSelect._isAlreadySelected) return;//他のSlotが既に選んでいるキャラクターは選べない

        _onConfirmed.OnNext(Unit.Default);

        HomeElement currentSlot = _homeElements.Value?.FirstOrDefault(element => element._instanceIndex == _selectedIndex);
        bool isCurrentSlotOwnCharacter = currentSlot != null && currentSlot._playerDataAsset == confirmedCharacterSelect._playerData;

        //今編集中のSlotが既に選んでいるキャラクターを再選択した場合は、割り当てを解除する
        SetPlayer(playerDataAsset: isCurrentSlotOwnCharacter ? null : confirmedCharacterSelect._playerData, index: _selectedIndex);

        OnBack();//一番深い階層なので、これ以上先に進むことはできない
    }

    void InitializeEnemyInformation(EnemyDataAsset enemyDataAsset)
    {
        _isSelectedInformation.Value = false;

        var enemyInformationElements = new List<EnemyInformationElement>
        {
            new EnemyInformationElement(editMenuElementType: EditMenuElementType.Back, index: 0),
            new EnemyInformationElement(editMenuElementType: EditMenuElementType.EnemyInformation, index: 1, enemyDataAsset: enemyDataAsset)
        };

        _enemyInformationConfirmSubscriptions.Dispose();
        _enemyInformationConfirmSubscriptions = new CompositeDisposable();
        foreach(EnemyInformationElement element in enemyInformationElements)
        {
            element.OnConfirmedFromEnemyInformation.Subscribe(OnEnemyInformationConfirmed).AddTo(_enemyInformationConfirmSubscriptions);
        }

        _enemyInformationElements.Value = enemyInformationElements;
    }
    void OnEnemyInformationConfirmed(EnemyInformationElement confirmedEnemyInformation)
    {
        _onConfirmed.OnNext(Unit.Default);
        if(confirmedEnemyInformation._editMenuElementType == EditMenuElementType.Back)
        {
            _isSelectedInformation.Value = false;
            OnBack();
            return;
        }

        _isSelectedInformation.Value = true;
    }

    void SetPlayer(PlayerDataAsset playerDataAsset, int index)
    {
        HomeElement selectedPlayer = _homeElements.Value?.FirstOrDefault(element => element._instanceIndex == index);
        if(selectedPlayer != null)
        {
            selectedPlayer._playerDataAsset = playerDataAsset;
            _homeElements.ForceNotify();
        }
        else
        {
            Debug.LogWarning($"index: {index} の HomeElement が見つかりませんでした。");
        }

    }


}
public enum EditMenuType
{
    MissionSelect,
    DifficultySelect,
    Home,
    CharacterSelect,
    EnemyInformation
}
