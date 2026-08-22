using System.Threading;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

public class BattleInitializer : IAsyncStartable
{
    private readonly BattleMemberManager _battleMemberManager;
    private readonly TurnManager _turnManager;
    private readonly Turn_ViewModel _turnViewModel;
    private readonly BattleLoop _battleLoop;

    public BattleInitializer(
        BattleMemberManager battleMemberManager,
        TurnManager turnManager,
        Turn_ViewModel turnViewModel,
        BattleLoop battleLoop)
    {
        _battleMemberManager = battleMemberManager;
        _turnManager = turnManager;
        _turnViewModel = turnViewModel;
        _battleLoop = battleLoop;
    }

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        await _battleLoop.RunAsync(cancellation);
    }
}
