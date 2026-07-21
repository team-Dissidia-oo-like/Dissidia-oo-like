using System.Threading.Tasks;
using UnityEngine;

public class BattleInitializer
{
    private readonly CharacterDatabase _characterDatabase;
    private readonly BattleMemberManager _battleMemberManager;
    private readonly TurnManager _turnManager;
    private readonly Turn_ViewModel _turnViewModel;

    public BattleInitializer(
        CharacterDatabase characterDatabase,
        BattleMemberManager battleMemberManager,
        TurnManager turnManager,
        Turn_ViewModel turnViewModel)
    {
        _characterDatabase = characterDatabase;
        _battleMemberManager = battleMemberManager;
        _turnManager = turnManager;
        _turnViewModel = turnViewModel;
    }

    public async Task Initialize()
    {
        // ここにバトル開始前の初期化処理を書く
        await _characterDatabase.InitializeAsync("Enemy");
    }
}
