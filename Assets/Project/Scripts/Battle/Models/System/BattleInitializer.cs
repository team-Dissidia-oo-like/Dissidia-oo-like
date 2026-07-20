using System.Threading.Tasks;
using UnityEngine;

public class BattleInitializer
{
    private readonly CharacterDatabase _characterDatabase;
    private readonly MemberManager _memberManager;
    private readonly TurnManager _turnManager;
    private readonly Turn_ViewModel _turnViewModel;

    public BattleInitializer(
        CharacterDatabase characterDatabase,
        MemberManager memberManager,
        TurnManager turnManager,
        Turn_ViewModel turnViewModel)
    {
        _characterDatabase = characterDatabase;
        _memberManager = memberManager;
        _turnManager = turnManager;
        _turnViewModel = turnViewModel;
    }

    public async Task Initialize()
    {
        // ここにバトル開始前の初期化処理を書く
        await _characterDatabase.InitializeAsync("Enemy");
    }
}
