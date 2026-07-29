using UnityEngine;
using R3;
using System.Collections.Generic;
using UnityEditor;
using System;

public class EditMenuManager
{
    public EditMenuManager(
        EditCursorSystem editCursorSystem,
        MissionManager missionManager,
        EditMemberManager editMemberManager)
    {
        editCursorSystem.CursorIndex.Subscribe(index => _currentCursorIndex = index);
        editCursorSystem.CurrentCursorType.Subscribe(type => _cursorType = type);

        editMemberManager.PlayerDatabase.Subscribe(playerDataAssets => SetCharacterSelectElements(playerDataAssets));

        missionManager.Missions.Subscribe(missions => SetMissionSelectElements(missions));

        InitializeDifficulty();
    }
    int _currentCursorIndex;
    CursorType _cursorType;
    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;

    readonly ReactiveProperty<MenuElements> _menuElements = new ();
    public ReadOnlyReactiveProperty<MenuElements> MenuElements => _menuElements;

    void SetMissionSelectElements(List<MissionDataAsset> missionDataAssets)
    {
        var menuElements = _menuElements;
        menuElements.Value.missionSelectElements = new List<MissionSelectElement>();

        foreach(MissionDataAsset missionDataAsset in missionDataAssets)
        {
            menuElements.Value.missionSelectElements.Add(new MissionSelectElement(missionDataAsset));
        }
        _menuElements.Value = menuElements.Value;
    }
    void InitializeDifficulty()
    {
        var menuElements = _menuElements;
        menuElements.Value.difficultySelectElements = new List<DifficultySelectElement>();
        foreach(Difficulty difficulty in (Difficulty[])Enum.GetValues(typeof(Difficulty)))
        {
            menuElements.Value.difficultySelectElements.Add(new DifficultySelectElement(difficulty));
        }
        _menuElements.Value = menuElements.Value;
    }
    void SetHomeElements()
    {
        
    }
    void SetCharacterSelectElements(List<PlayerDataAsset> playerDataAssets)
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
