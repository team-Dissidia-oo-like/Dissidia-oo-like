using UnityEngine;
using R3;
using System.Collections.Generic;
using UnityEditor;
using System;
using System.Linq;

public class EditMenuManager
{
    public EditMenuManager(
        MissionDatabase missionDatabase,
        EditMemberManager editMemberManager,

        MissionSelectElement missionSelectElement,
        DifficultySelectElement difficultySelectElement,
        HomeElement homeElement,
        CharacterSelectElement characterSelectElement,
        EnemyInformationElement enemyInformationElement)
    {
        editMemberManager.PlayerDatabase.Subscribe(playerDataAssets => InitializeCharacterSelect(playerDataAssets));

        if(missionDatabase.IsLoadedMissions.CurrentValue) InitializeMissionSelect(missionDatabase.Missions);
        else Debug.LogError("missionDBのロードが完了していません");

        InitializeDifficulty();

        //--- 以下は各要素でConfirmedされたときの処理 ---

        missionSelectElement.OnConfirmedFromMissionSelect.Subscribe(missionSelect => 
        {
            _currentMission = missionSelect._missionData;
            Backup(missionSelect._menuType, missionSelect._instanceIndex);
            ChangeMenuType(EditMenuType.DifficultySelect);
        });

        difficultySelectElement.OnConfirmedFromDifficulty.Subscribe(comfirmedDifficulty => 
        {
            if(comfirmedDifficulty._editMenuElementType == EditMenuElementType.Back) OnBack();
            else
            {
                InitializeHome(_currentMission.DifficultyEnemyPairs, comfirmedDifficulty._difficulty);
                Backup(comfirmedDifficulty._menuType, comfirmedDifficulty._instanceIndex);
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

            Backup(confirmedHomeElement._menuType, confirmedHomeElement._instanceIndex);

            switch (confirmedHomeElement._editMenuElementType)
            {
                case EditMenuElementType.CharacterFrame:
                    _selectedIndex = confirmedHomeElement._instanceIndex;
                    ChangeMenuType(EditMenuType.CharacterSelect);
                break;

                case EditMenuElementType.EnemyFrame:
                    _selectedIndex = confirmedHomeElement._instanceIndex;
                    InitializeEnemyInformation(confirmedHomeElement._enemyDataAsset);
                    ChangeMenuType(EditMenuType.EnemyInformation);
                break;

                case EditMenuElementType.Submit:
                    _submited.OnNext(editMemberManager.PlayerMembers.CurrentValue);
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
                _isSelectedInformation.Value = false;
                OnBack();
                return;
            }

            _isSelectedInformation.Value = true;
        });

    }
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

    readonly ReactiveProperty<List<PlayerDataAsset>> _selectedPlayers = new(new List<PlayerDataAsset>(3));
    public ReadOnlyReactiveProperty<List<PlayerDataAsset>> SelectedPlayers => _selectedPlayers;

    readonly ReactiveProperty<bool> _isSelectedInformation = new(false);
    public ReadOnlyReactiveProperty<bool> IsSelectedInformation => _isSelectedInformation;

    //Cancel押下時の判断はEditCursorSystem側の責務なので、フラグの書き換えだけをここで受け付ける
    public void ExitScrollMode()
    {
        if(_isSelectedInformation.Value) _isSelectedInformation.Value = false;
    }

    readonly Subject<List<PlayerDataPositionPair>> _submited = new();
    public Observable<List<PlayerDataPositionPair>> Submited => _submited;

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
                maxIndex = _missionSelectElements.CurrentValue.Count;
            break;

            case EditMenuType.DifficultySelect:
                maxIndex = _difficultySelectElements.CurrentValue.Count;
            break;

            case EditMenuType.Home:
                maxIndex = _homeElements.CurrentValue.Count;
            break;

            case EditMenuType.CharacterSelect:
                maxIndex = _characterSelectElements.CurrentValue.Count;
            break;

            case EditMenuType.EnemyInformation:
                maxIndex = _enemyInformationElements.CurrentValue.Count;
            break;

            default:
                Debug.LogError("存在しないMenuTypeを引きました");
            break;
        }
        return maxIndex;
    }
    int BackIndexFor(EditMenuType menuType)
    {
        switch (menuType)
        {
            case EditMenuType.MissionSelect:
                return FindBackIndex(_missionSelectElements.CurrentValue);

            case EditMenuType.DifficultySelect:
                return FindBackIndex(_difficultySelectElements.CurrentValue);

            case EditMenuType.Home:
                return FindBackIndex(_homeElements.CurrentValue);

            case EditMenuType.CharacterSelect:
                return FindBackIndex(_characterSelectElements.CurrentValue);

            case EditMenuType.EnemyInformation:
                return FindBackIndex(_enemyInformationElements.CurrentValue);

            default:
                return -1;
        }
    }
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
        _missionSelectElements.Value = missionSelectElements;

        //MissionSelectの要素が確定したら、その要素に合わせたコンテキストをCursorSystemに渡す。
        //メソッドではChangeと言っているが、ここで呼んでいる時だけはCursorSystemのイニシャライズに近いことをやっている。
        ChangeMenuType(EditMenuType.MissionSelect, 0);//初回だけInitialIndexを0から開始する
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
            i++;
            difficultySelectElements.Add(new DifficultySelectElement(
                difficulty: difficulty,
                index:i,
                editMenuElementType: EditMenuElementType.MissionDifficulty));
        }

        _difficultySelectElements.Value = difficultySelectElements;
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

        _homeElements.Value = homeElements;
    }
    void InitializeCharacterSelect(List<PlayerDataAsset> playerDataAssets)
    {
        int i = 0;
        var characterSelectElements = new List<CharacterSelectElement>
        {new CharacterSelectElement(editMenuElementType: EditMenuElementType.Character, index: i)};

        foreach(PlayerDataAsset playerDataAsset in playerDataAssets)
        {
            i++;
            characterSelectElements.Add(
                new CharacterSelectElement(editMenuElementType: EditMenuElementType.Character, index: i, playerDataAsset: playerDataAsset)
            );
        }

        _characterSelectElements.Value = characterSelectElements;
    }
    void InitializeEnemyInformation(EnemyDataAsset enemyDataAsset)
    {
        _isSelectedInformation.Value = false;

        var enemyInformationElements = new List<EnemyInformationElement>
        {
            new EnemyInformationElement(editMenuElementType: EditMenuElementType.Back, index: 0),
            new EnemyInformationElement(editMenuElementType: EditMenuElementType.EnemyInformation, index: 1, enemyDataAsset: enemyDataAsset)
        };
        _enemyInformationElements.Value = enemyInformationElements;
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
