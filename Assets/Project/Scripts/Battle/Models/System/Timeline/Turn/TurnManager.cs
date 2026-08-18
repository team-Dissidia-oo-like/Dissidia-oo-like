using System.Collections.Generic;
using R3;

public class TurnManager
{
    public const int DefaultPreviewCount = 8;

    public TurnManager(BattleMemberManager battleMemberManager, TurnOrderCalculator turnOrderCalculator)
    {
        _characters = battleMemberManager.Characters;
        _turnOrderCalculator = turnOrderCalculator;
        RefreshUpcomingTurns();
    }

    readonly IReadOnlyList<CharacterStatus> _characters;
    readonly TurnOrderCalculator _turnOrderCalculator;

    readonly ReactiveProperty<IReadOnlyList<TurnNode>> _upcomingTurns = new(new List<TurnNode>());
    public ReadOnlyReactiveProperty<IReadOnlyList<TurnNode>> UpcomingTurns => _upcomingTurns;

    // 現在のゲージ状態から1手進め、行動するキャラを確定する(アビリティ選択などの処理自体は行わない)
    public CharacterStatus AdvanceTurn()
    {
        var actedNode = _turnOrderCalculator.Advance(_characters);
        RefreshUpcomingTurns();
        return actedNode.Actor;
    }

    void RefreshUpcomingTurns()
    {
        _upcomingTurns.Value = _turnOrderCalculator.Simulate(_characters, DefaultPreviewCount);
    }
}