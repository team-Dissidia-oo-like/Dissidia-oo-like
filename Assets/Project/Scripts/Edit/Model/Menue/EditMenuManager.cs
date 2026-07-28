using UnityEngine;
using R3;
using System.Collections.Generic;
using UnityEditor;

public class EditMenuManager
{
    public EditMenuManager(EditCursorSystem editCursorSystem, MissionManager missionManager, EditMemberManager editMemberManager)
    {
        editCursorSystem.CursorIndex.Subscribe(index => _currentCursorIndex = index);
        editCursorSystem.CurrentCursorType.Subscribe(type => _cursorType = type);

        editMemberManager.PlayerDatabase.Subscribe(playerDataAssets => SetCharacterSelectElements(playerDataAssets));

        missionManager.Missions.Subscribe(missions => SetMissionSelectElements(missions));
    }
    int _currentCursorIndex;
    CursorType _cursorType;
    readonly ReactiveProperty<CursorSetupData> _setupData = new();
    public ReadOnlyReactiveProperty<CursorSetupData> SetupData => _setupData;

    readonly ReactiveProperty<MenuElements> _menuElements = new ();
    public ReadOnlyReactiveProperty<MenuElements> MenuElements => _menuElements;

    void SetMissionSelectElements(List<MissionDataAsset> missionDataAssets)
    {
        //ここは後で描き変える
        //そもそもStructで定義したのが間違いだったため
        var currentElements = _menuElements.Value;

        var newMissionElements = new List<MissionSelectElement>();
        foreach (var missionDataAsset in missionDataAssets)
        {
            newMissionElements.Add(new MissionSelectElement(missionDataAsset));
        }
        
        currentElements._missionSelectElements = newMissionElements;

        _menuElements.Value = currentElements;
    }
    void SetCharacterSelectElements(List<PlayerDataAsset> playerDataAssets)
    {
        
    }
}
public struct MenuElements
{
    public List<MissionSelectElement> _missionSelectElements;
    public List<DifficultySelectElement> _difficultySelectElements;
    public List<HomeElement> _homeElements;
    public List<CharacterSelectElement> _characterSelectElements;
    public List<EnemyInformationElement> _enemyInformationElements;
}
