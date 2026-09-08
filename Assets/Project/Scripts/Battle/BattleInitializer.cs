using System.Threading;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

public class BattleInitializer : IAsyncStartable
{
    private readonly BattleMemberManager _battleMemberManager;
    private readonly TurnManager _turnManager;
    private readonly Turn_ViewModel _turnViewModel;
    private readonly BattleLoop _battleLoop;
    private readonly BattleResultState _battleResultState;

    public BattleInitializer(
        BattleMemberManager battleMemberManager,
        TurnManager turnManager,
        Turn_ViewModel turnViewModel,
        BattleLoop battleLoop,
        BattleResultState battleResultState)
    {
        _battleMemberManager = battleMemberManager;
        _turnManager = turnManager;
        _turnViewModel = turnViewModel;
        _battleLoop = battleLoop;
        _battleResultState = battleResultState;
    }

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var result = await _battleLoop.RunAsync(cancellation);
        _battleResultState.Notify(result);
    }
}
