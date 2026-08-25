using System;
using System.Collections.Generic;
using R3;

public class TurnManager
{
    public const int DefaultPreviewCount = 6;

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

    // 行動キャラ自身の手番が終了したタイミングで発火する(バフ・デバフの持続ターン減算などが購読する)
    public event Action<CharacterStatus> TurnEnded;

    // 現在のゲージ状態から1手進め、行動するキャラを確定する(アビリティ選択などの処理自体は行わない)
    public CharacterStatus AdvanceTurn()
    {
        var actedNode = _turnOrderCalculator.Advance(_characters);
        RefreshUpcomingTurns();
        return actedNode.Actor;
    }

    // 行動キャラの手番終了を通知する(呼び出し元は、そのキャラの行動が完全に終わったタイミングで呼ぶ想定)
    public void EndTurn(CharacterStatus actor)
    {
        TurnEnded?.Invoke(actor);
    }

    void RefreshUpcomingTurns()
    {
        _upcomingTurns.Value = _turnOrderCalculator.Simulate(_characters, DefaultPreviewCount);
    }
}