using System.Threading.Tasks;
using UnityEngine;

public class BattleInitializer
{
    private readonly BattleMemberManager _battleMemberManager;
    private readonly TurnManager _turnManager;
    private readonly Turn_ViewModel _turnViewModel;

    public BattleInitializer(
        BattleMemberManager battleMemberManager,
        TurnManager turnManager,
        Turn_ViewModel turnViewModel)
    {
        _battleMemberManager = battleMemberManager;
        _turnManager = turnManager;
        _turnViewModel = turnViewModel;
    }

    public async Task Initialize()
    {
        
    }
}
