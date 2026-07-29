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

        missionSelectElement.OnConfirmedFromMissionSelect.Subscribe(missionData => 
        {
            _currentMission = missionData;
            ChangeMenuType(MenuType.DifficultySelect, 1, _menuElements.CurrentValue.difficultySelectElements.Count);
        });

        difficultySelectElement.OnConfirmedFromDifficulty.Subscribe(comfirmedDifficulty => 
        {
            InitializeHome(_currentMission.DifficultyEnemyPairs, comfirmedDifficulty);
            // Backを押した場合の分岐をここに書く
            // そのために、各ElementのSubjectの型を見直す
            ChangeMenuType(MenuType.Home, 1, _menuElements.CurrentValue.homeElements.Count);
        });

        homeElement.OnConfirmedFromHome.Subscribe(confirmedHomeElement =>
        {
            switch (confirmedHomeElement.Item1)
            {
                case EditMenuElementType.Back:
                break;

                case EditMenuElementType.CharacterFream:
                break;

                case EditMenuElementType.EnemyFream:
                break;

                case EditMenuElementType.Submit:
                break;

                default:
                    Debug.LogError("存在しないEnumを引きました");
                break;
            }
        });

    }
    int _currentCursorIndex;
    MenuType _cursorType;
    MissionDataAsset _currentMission;
    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;
    void ChangeMenuType(MenuType menuType, int initialIndex, int maxIndex) => _setupData.Value = new CursorSetupData(menuType, initialIndex, maxIndex);

    readonly ReactiveProperty<MenuElements> _menuElements = new ();
    public ReadOnlyReactiveProperty<MenuElements> MenuElements => _menuElements;

    void InitializeMissionSelect(List<MissionDataAsset> missionDataAssets)
    {
        var menuElements = _menuElements;
        menuElements.Value.missionSelectElements = new List<MissionSelectElement>();

        foreach(MissionDataAsset missionDataAsset in missionDataAssets)
        {
            menuElements.Value.missionSelectElements.Add(new MissionSelectElement(missionDataAsset, EditMenuElementType.MissionFrame));
        }
        _menuElements.Value = menuElements.Value;

        //MissionSelectの要素が確定したら、その要素に合わせたコンテキストをCursorSystemに渡す。
        //メソッドではChangeと言っているが、ここで呼んでいる時だけはイニシャライズに近いことをやっている。
        ChangeMenuType(MenuType.MissionSelect, 0, _menuElements.CurrentValue.missionSelectElements.Count);
    }
    void InitializeDifficulty()
    {
        var menuElements = _menuElements;
        menuElements.Value.difficultySelectElements = new List<DifficultySelectElement> { new DifficultySelectElement(Difficulty.None, EditMenuElementType.Back) };
        foreach(Difficulty difficulty in (Difficulty[])Enum.GetValues(typeof(Difficulty)))
        {
            menuElements.Value.difficultySelectElements.Add(new DifficultySelectElement(difficulty, EditMenuElementType.MissionDifficulty));
        }
        _menuElements.Value = menuElements.Value;
    }
    void InitializeHome(List<DifficultyEnemyPair> difficultyEnemyPairs, Difficulty difficulty)
    {
        var menuElements = _menuElements;
        var difficultyEnemyPair = difficultyEnemyPairs.FirstOrDefault(dep => dep.difficulty == difficulty);

        menuElements.Value.homeElements = new List<HomeElement>
        {
            new HomeElement(EditMenuElementType.Back),

            new HomeElement(EditMenuElementType.CharacterFream),
            new HomeElement(EditMenuElementType.CharacterFream),
            new HomeElement(EditMenuElementType.CharacterFream)
        };

        foreach(EnemyDataAsset enemyDataAsset in difficultyEnemyPair.enemies)
        {
            menuElements.Value.homeElements.Add(new HomeElement(EditMenuElementType.EnemyFream, enemyDataAsset));
        }
        menuElements.Value.homeElements.Add(new HomeElement(EditMenuElementType.Submit));

        _menuElements.Value = menuElements.Value;
    }
    void InitializeCharacterSelect(List<PlayerDataAsset> playerDataAssets)
    {
        
    }
}
public class MenuElements
{
    public List<MissionSelectElement> missionSelectElements;
    public List<DifficultySelectElement> difficultySelectElements;
    public List<HomeElement> homeElements;
    public List<CharacterSelectElement> characterSelectElements;
    public List<EnemyInformationElement> enemyInformationElements;
}
public enum MenuType
{
    MissionSelect,
    DifficultySelect,
    Home,
    CharacterSelect,
    EnemyInformation
}
