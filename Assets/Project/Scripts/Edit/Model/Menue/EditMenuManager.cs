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
        HomeElement homeElement)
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
                SetHome(_currentMission.DifficultyEnemyPairs, comfirmedDifficulty._difficulty);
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
                    ChangeMenuType(EditMenuType.CharacterSelect);
                break;

                case EditMenuElementType.EnemyFream:
                    ChangeMenuType(EditMenuType.EnemyInformation);
                break;

                case EditMenuElementType.Submit:
                break;

                default:
                    Debug.LogError("存在しないEnumを引きました");
                return;
            }
        });

    }
    int _currentCursorIndex;
    EditMenuType _cursorType;
    MissionDataAsset _currentMission;
    Stack<CursorSetupData> _cache = new Stack<CursorSetupData>();
    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;
    readonly ReactiveProperty<EditMenuElements> _menuElements = new ();
    public ReadOnlyReactiveProperty<EditMenuElements> MenuElements => _menuElements;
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
                if(maxIndex < 0) Debug.LogError($"maxIndex が {maxIndex} です");
                else Debug.LogError("存在しないMenuTypeを引きました");
            break;
        }
        return maxIndex;        
    }
    void OnBack()
    {
        if(_cache.Count < 0)return;
        _setupData.Value = _cache.Pop();
    }
    void Backup(EditMenuType menuType, int instanceIndex, int maxIndex) => _cache.Push(new(menuType, instanceIndex, maxIndex));
    

    void InitializeMissionSelect(List<MissionDataAsset> missionDataAssets)
    {
        var menuElements = _menuElements;
        menuElements.Value.missionSelectElements = new List<MissionSelectElement>();

        int i = 0;
        foreach(MissionDataAsset missionDataAsset in missionDataAssets)
        {
            menuElements.Value.missionSelectElements.Add(new MissionSelectElement(
                missionDataAsset: missionDataAsset,
                editMenuElementType: EditMenuElementType.MissionFrame,
                index: i));
            i++;
        }
        _menuElements.Value = menuElements.Value;

        //MissionSelectの要素が確定したら、その要素に合わせたコンテキストをCursorSystemに渡す。
        //メソッドではChangeと言っているが、ここで呼んでいる時だけはイニシャライズに近いことをやっている。
        ChangeMenuType(EditMenuType.MissionSelect, 0);//初回だけInitialIndexを0から開始する
    }
    void InitializeDifficulty()
    {
        var menuElements = _menuElements;
        menuElements.Value.difficultySelectElements = new List<DifficultySelectElement> { new DifficultySelectElement(
            difficulty: Difficulty.None,
            index: 0,
            editMenuElementType: EditMenuElementType.Back) };
    
        int i = 0;
        foreach(Difficulty difficulty in (Difficulty[])Enum.GetValues(typeof(Difficulty)))
        {
            menuElements.Value.difficultySelectElements.Add(new DifficultySelectElement(
                difficulty: difficulty,
                index:i,
                editMenuElementType: EditMenuElementType.MissionDifficulty));
            i++;
        }
        _menuElements.Value = menuElements.Value;
    }
    void SetHome(List<DifficultyEnemyPair> difficultyEnemyPairs, Difficulty difficulty)
    {
        var menuElements = _menuElements;
        var difficultyEnemyPair = difficultyEnemyPairs.FirstOrDefault(dep => dep.difficulty == difficulty);

        menuElements.Value.homeElements = new List<HomeElement>
        {
            new HomeElement(editMenuElementType: EditMenuElementType.Back, index: 0),

            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFream, index: 1),
            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFream, index: 2),
            new HomeElement(editMenuElementType: EditMenuElementType.CharacterFream, index: 3)
        };

        int i = 4;
        foreach(EnemyDataAsset enemyDataAsset in difficultyEnemyPair.enemies)
        {
            menuElements.Value.homeElements.Add(new HomeElement(
                editMenuElementType: EditMenuElementType.EnemyFream,
                index: i,
                enemyDataAssets: enemyDataAsset));
            i++;
        }
        menuElements.Value.homeElements.Add(new HomeElement(editMenuElementType: EditMenuElementType.Submit, index: i));

        _menuElements.Value = menuElements.Value;
    }
    void InitializeCharacterSelect(List<PlayerDataAsset> playerDataAssets)
    {
        
    }
}
public class EditMenuElements//後でやる：Editをクラス名の最初に付ける
{
    public List<MissionSelectElement> missionSelectElements;
    public List<DifficultySelectElement> difficultySelectElements;
    public List<HomeElement> homeElements;
    public List<CharacterSelectElement> characterSelectElements;
    public List<EnemyInformationElement> enemyInformationElements;
}
public enum EditMenuType
{
    MissionSelect,
    DifficultySelect,
    Home,
    CharacterSelect,
    EnemyInformation
}
