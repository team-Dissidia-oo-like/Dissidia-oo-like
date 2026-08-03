using System.Threading.Tasks;
using UnityEngine;

public class EditInitializer
{
    private readonly CharacterDatabase _characterDatabase;
    private readonly MissionDatabase _missionDatabase;
    private readonly EditMemberManager _editMemberManager;
    private readonly MissionManager _missionManager;

    public EditInitializer(
        CharacterDatabase characterDatabase,
        MissionDatabase missionDatabase,
        EditMemberManager editMemberManager,
        MissionManager missionManager)
    {
        _characterDatabase = characterDatabase;
        _missionDatabase = missionDatabase;
        _editMemberManager = editMemberManager;
        _missionManager = missionManager;
    }

    public async Task Initialize()
    {
        // ここにバトル開始前の初期化処理を書く
        await _characterDatabase.LoadPlayerDataAssetsAsync();
        await _missionDatabase.LoadMissionDataAssetsAsync();
        await _editMemberManager.EditMemberInitialize(_characterDatabase);
    }
}
