using System.Collections.Generic;
using R3;

// TurnManagerの値をViewへそのまま中継する薄いViewModel。
public class Turn_ViewModel
{
    public Turn_ViewModel(TurnManager turnManager)
    {
        UpcomingTurns = turnManager.UpcomingTurns;
    }

    public ReadOnlyReactiveProperty<IReadOnlyList<TurnNode>> UpcomingTurns { get; }
}
