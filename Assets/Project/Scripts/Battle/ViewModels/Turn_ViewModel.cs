using System.Collections.Generic;
using R3;

// TurnManagerの値をViewへそのまま中継する薄いViewModel。
public class Turn_ViewModel
{
    readonly TurnManager _turnManager;

    public Turn_ViewModel(TurnManager turnManager)
    {
        _turnManager = turnManager;
        UpcomingTurns = turnManager.UpcomingTurns;
    }

    public ReadOnlyReactiveProperty<IReadOnlyList<TurnNode>> UpcomingTurns { get; }

    // ターン順ストリップの演出開始/終了をViewから受け取り、TurnManagerへ中継する
    public void NotifyTurnDisplayReady(bool isReady)
    {
        _turnManager.NotifyTurnDisplayReady(isReady);
    }
}
