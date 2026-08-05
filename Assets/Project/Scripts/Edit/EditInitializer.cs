using System.Threading.Tasks;
using UnityEngine;

public class EditInitializer
{
    private readonly EditMemberManager _editMemberManager;
    public EditInitializer(
        EditMemberManager editMemberManager)
    {
        _editMemberManager = editMemberManager;
    }

    public async Task Initialize()
    {
        // ここにバトル開始前の初期化処理を書く
    }
}
