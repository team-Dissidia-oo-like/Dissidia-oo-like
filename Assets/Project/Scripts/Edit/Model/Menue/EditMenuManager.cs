using UnityEngine;
using R3;
using System.Collections.Generic;
using UnityEditor;
using System;
using System.Linq;

public class EditMenuManager
{
    public EditMenuManager(
        EditCursorSystem editCursorSystem,
        MissionManager missionManager,
        EditMemberManager editMemberManager,
        
        MissionSelectElement missionSelectElement,
        DifficultySelectElement difficultySelectElement,
        HomeElement homeElement,
        CharacterSelectElement characterSelectElement,
        EnemyInformationElement enemyInformationElement)
    {
        editCursorSystem.CursorIndex.Subscribe(index => _currentCursorIndex = index);
        editCursorSystem.CurrentCursorType.Subscribe(type => _cursorType = type);

        editMemberManager.PlayerDatabase.Subscribe(playerDataAssets => InitializeCharacterSelect(playerDataAssets));

        missionManager.Missions.Subscribe(missions => InitializeMissionSelect(missions));

        InitializeDifficulty();

        //--- 以下は各要素でConfirmedされたときの処理 ---

        missionSelectElement.OnConfirmedFromMissionSelect.Subscribe(missionSelect => 
        {
            _currentMission = missionSelect._missionData;
            Backup(missionSelect._menuType, missionSelect._instanceIndex, MaxIndex(missionSelect._menuType));
            ChangeMenuType(EditMenuType.DifficultySelect);
        });

        difficultySelectElement.OnConfirmedFromDifficulty.Subscribe(comfirmedDifficulty => 
        {
            if(comfirmedDifficulty._editMenuElementType == EditMenuElementType.Back) OnBack();
            else
            {
                InitializeHome(_currentMission.DifficultyEnemyPairs, comfirmedDifficulty._difficulty);
                Backup(comfirmedDifficulty._menuType, comfirmedDifficulty._instanceIndex, MaxIndex(comfirmedDifficulty._menuType));
                ChangeMenuType(EditMenuType.Home); 
            }
        });

        homeElement.OnConfirmedFromHome.Subscribe(confirmedHomeElement =>
        {
            if(confirmedHomeElement._editMenuElementType == EditMenuElementType.Back)
            {
                OnBack();
                return;
            }

            Backup(confirmedHomeElement._menuType, confirmedHomeElement._instanceIndex, MaxIndex(confirmedHomeElement._menuType));

            switch (confirmedHomeElement._editMenuElementType)
            {
                case EditMenuElementType.CharacterFream:
                    _selectedIndex = confirmedHomeElement._instanceIndex;
                    ChangeMenuType(EditMenuType.CharacterSelect);
                break;

                case EditMenuElementType.EnemyFream:
                    _selectedIndex = confirmedHomeElement._instanceIndex;
                    InitializeEnemyInformation(confirmedHomeElement._enemyDataAsset);
                    ChangeMenuType(EditMenuType.EnemyInformation);
                break;

                case EditMenuElementType.Submit:
                    _submited.OnNext(editMemberManager.Players.CurrentValue);
                break;

                default:
                    Debug.LogError("存在しないEnumを引きました");
                return;
            }
        });

        characterSelectElement.OnConfirmedFromCharacterSelect.Subscribe(confirmedCharacterSelect =>
        {
            if(confirmedCharacterSelect._editMenuElementType == EditMenuElementType.Back)
            {
                OnBack();
                return;
            }

            SetPlayer(playerDataAsset: confirmedCharacterSelect._playerData, index: _selectedIndex);

            OnBack();//一番深い階層なので、これ以上先に進むことはできない
        });

        enemyInformationElement.OnConfirmedFromEnemyInformation.Subscribe(confirmedEnemyInformation =>
        {
            if(confirmedEnemyInformation._editMenuElementType == EditMenuElementType.Back)
            {
                OnBack();
                return;
            }

            _isSelectedInformation.Value = true;//EnemyInformationのCursorSystemの操作をTrueとFalseの2パターン用意する
        });

    }
    int _currentCursorIndex;
    EditMenuType _cursorType;
    MissionDataAsset _currentMission;
    int _selectedIndex;
    Stack<CursorSetupData> _cache = new Stack<CursorSetupData>();

    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;

    readonly ReactiveProperty<List<MissionSelectElement>> _missionSelectElements = new();
    public ReadOnlyReactiveProperty<List<MissionSelectElement>> MissionSelectElements => _missionSelectElements;
    readonly ReactiveProperty<List<DifficultySelectElement>> _difficultySelectElements = new();
    public ReadOnlyReactiveProperty<List<DifficultySelectElement>> DifficultySelectElements => _difficultySelectElements;
    readonly ReactiveProperty<List<HomeElement>> _homeElements = new();
    public ReadOnlyReactiveProperty<List<HomeElement>> HomeElements => _homeElements;
    readonly ReactiveProperty<List<CharacterSelectElement>> _characterSelectElements = new();
    public ReadOnlyReactiveProperty<List<CharacterSelectElement>> CharacterSelectElements => _characterSelectElements;
    readonly ReactiveProperty<List<EnemyInformationElement>> _enemyInformationElements = new();
    public ReadOnlyReactiveProperty<List<EnemyInformationElement>> EnemyInformationElements => _enemyInformationElements;

    readonly ReactiveProperty<List<PlayerDataAsset>> _selectedPlayers = new(new List<PlayerDataAsset>(3));
    public ReadOnlyReactiveProperty<List<PlayerDataAsset>> SelectedPlayers => _selectedPlayers;

    readonly ReactiveProperty<bool> _isSelectedInformation = new(false);
    public ReadOnlyReactiveProperty<bool> IsSelectedInformation => _isSelectedInformation;

    readonly Subject<List<PlayerDataPositionPair>> _submited = new();
    public Observable<List<PlayerDataPositionPair>> Submited => _submited;

    void ChangeMenuType(EditMenuType menuType, int initialIndex = 1)
    {
        int maxIndex;
        maxIndex = MaxIndex(menuType);

        _setupData.Value = new CursorSetupData(menuType, initialIndex, maxIndex);
    }
    int MaxIndex(EditMenuType menuType)
    {
        int maxIndex = -1;
        switch (menuType)
        {
            case EditMenuType.MissionSelect:
                maxIndex = _menuElements.CurrentValue.missionSelectElements.Count;
            break;

            case EditMenuType.DifficultySelect:
                maxIndex = _menuElements.CurrentValue.difficultySelectElements.Count;
            break;

            case EditMenuType.Home:
                maxIndex = _menuElements.CurrentValue.homeElements.Count;
            break;

            case EditMenuType.CharacterSelect:
                maxIndex = _menuElements.CurrentValue.characterSelectElements.Count;
            break;

            case EditMenuType.EnemyInformation:
                maxIndex = _menuElements.CurrentValue.enemyInformationElements.Count;
            break;

            default:
                Debug.LogError("存在しないMenuTypeを引きました");
            break;
        }
        return maxIndex;        
    }
    void OnBack()
    {
        if(_cache.TryPop(out var result)) _setupData.Value = result;
    }
    void Backup(EditMenuType menuType, int instanceIndex, int maxIndex) => _cache.Push(new(menuType, instanceIndex, maxIndex));
    

    void InitializeMissionSelect(List<MissionDataAsset> missionDataAssets)
    {
        _menuElements.Value.missionSelectElements = new List<MissionSelectElement>();

        int i = 0;
        foreach(MissionDataAsset missionDataAsset in missionDataAssets)
        {
            _menuElements.Value.missionSelectElements.Add(new MissionSelectElement(
                missionDataAsset: missionDataAsset,
                editMenuElementType: EditMenuElementType.MissionFrame,
                index: i));
            i++;
        }
        _menuElements.ForceNotify();

        //MissionSelectの要素が確定したら、その要素に合わせたコンテキストをCursorSystemに渡す。
        //メソッドではChangeと言っているが、ここで呼んでいる時だけはCursorSystemのイニシャライズに近いことをやっている。
        ChangeMenuType(EditMenuType.MissionSelect, 0);//初回だけInitialIndexを0から開始する
    }
    void InitializeDifficulty()
    {
        
        int i = 0;
        _menuElements.Value.difficultySelectElements = new List<DifficultySelectElement> { new DifficultySelectElement(
            difficulty: Difficulty.None,
            index: i,
            editMenuElementType: EditMenuElementType.Back) };
            
        foreach(Difficulty difficulty in (Difficulty[])Enum.GetValues(typeof(Difficulty)))
        {
            i++;
            _menuElements.Value.difficultySelectElements.Add(new DifficultySelectElement(
                difficulty: difficulty,
                index:i,
                editMenuElementType: EditMenuElementType.MissionDifficulty));
        }
        _menuElements.ForceNotify();
    }
    void InitializeHome(List<DifficultyEnemyPair> difficultyEnemyPairs, Difficulty difficulty)
    {
        var difficultyEnemyPair = difficultyEnemyPairs.FirstOrDefault(dep => dep.difficulty == difficulty);

        _menuElements.Value.homeElements = new List<HomeElement>
        {
            new HomeElement(editMenuElementType: EditMenuElementType.Back, index: 0),

            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFream, index: 1),
            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFream, index: 2),
            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFream, index: 3)
        };

        int i = 4;
        foreach(EnemyDataAsset enemyDataAsset in difficultyEnemyPair.enemies)
        {
            _menuElements.Value.homeElements.Add(new HomeElement(
                editMenuElementType: EditMenuElementType.EnemyFream,
                index: i,
                enemyDataAsset: enemyDataAsset));
            i++;
        }
        _menuElements.Value.homeElements.Add(new HomeElement(editMenuElementType: EditMenuElementType.Submit, index: i));

        _menuElements.ForceNotify();
    }
    void InitializeCharacterSelect(List<PlayerDataAsset> playerDataAssets)
    {
        int i = 0;
        _menuElements.Value.characterSelectElements = new List<CharacterSelectElement>
        {new CharacterSelectElement(editMenuElementType: EditMenuElementType.Character, index: i)};

        foreach(PlayerDataAsset playerDataAsset in playerDataAssets)
        {
            i++;
            _menuElements.Value.characterSelectElements.Add(
                new CharacterSelectElement(editMenuElementType: EditMenuElementType.Character, index: i, playerDataAsset: playerDataAsset)
            );
        }

        _menuElements.ForceNotify();
    }
    void InitializeEnemyInformation(EnemyDataAsset enemyDataAsset)
    {
        _menuElements.Value.enemyInformationElements = new List<EnemyInformationElement>
        {
            new EnemyInformationElement(editMenuElementType: EditMenuElementType.Back, index: 0),
            new EnemyInformationElement(editMenuElementType: EditMenuElementType.EnemyInformation, index: 1, enemyDataAsset: enemyDataAsset)
        };
        _menuElements.ForceNotify();
    }

    void SetPlayer(PlayerDataAsset playerDataAsset, int index)
    {
        HomeElement selectedPlayer = _menuElements.Value.homeElements.FirstOrDefault(element => element._instanceIndex == index);
        selectedPlayer._playerDataAsset = playerDataAsset;
        _menuElements.ForceNotify();
    }


}
// public class EditMenuElements
// {
//     public List<MissionSelectElement> missionSelectElements = new();
//     public List<DifficultySelectElement> difficultySelectElements = new();
//     public List<HomeElement> homeElements = new();
//     public List<CharacterSelectElement> characterSelectElements = new();
//     public List<EnemyInformationElement> enemyInformationElements = new();
// }
public enum EditMenuType
{
    MissionSelect,
    DifficultySelect,
    Home,
    CharacterSelect,
    EnemyInformation
}
