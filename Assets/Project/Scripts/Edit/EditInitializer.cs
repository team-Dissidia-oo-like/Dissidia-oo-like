using System.Threading.Tasks;
using UnityEngine;

public class EditInitializer
{
    private readonly CharacterDatabase _characterDatabase;
    private readonly EditMemberManager _editMemberManager;

    public EditInitializer(
        CharacterDatabase characterDatabase,
        EditMemberManager editMemberManager)
    {
        _characterDatabase = characterDatabase;
        _editMemberManager = editMemberManager;
    }

    public async Task Initialize()
    {
        // ここにバトル開始前の初期化処理を書く
        await _characterDatabase.InitializeAsync("Enemy");
        await _editMemberManager.EditInitialize(_characterDatabase);
    }
}
