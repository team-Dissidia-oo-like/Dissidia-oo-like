using System.Threading;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

public class EditInitializer : IAsyncStartable
{
    private readonly EditMemberManager _editMemberManager;
    public EditInitializer(
        EditMemberManager editMemberManager)
    {
        _editMemberManager = editMemberManager;
    }

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        // ここにバトル開始前の初期化処理を書く
    }
}
