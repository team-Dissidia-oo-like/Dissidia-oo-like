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

    // ターン順ストリップ(View側)のノード消化/シフト演出が完了しているかどうか。
    // Viewが演出の開始/終了に合わせてNotifyTurnDisplayReadyを呼び、BattleLoopはこれがtrueになるまで
    // 次の手番の処理(アビリティ選択の表示など)を待機する。
    readonly ReactiveProperty<bool> _isTurnDisplayReady = new(true);
    public ReadOnlyReactiveProperty<bool> IsTurnDisplayReady => _isTurnDisplayReady;

    // 追加ターン中の本人(D-223)。追加ターンでなければnull。BattleLoopがBeginExtraTurnで立て、EndTurnで戻す。
    // Viewはこれを購読してターン順ストリップの先頭ノードに追加ターンの印を出す(待たなくてよい状態表示なので、完了通知は返さない)
    readonly ReactiveProperty<CharacterStatus> _extraTurnActor = new(null);
    public ReadOnlyReactiveProperty<CharacterStatus> ExtraTurnActor => _extraTurnActor;

    // 行動キャラ自身の手番が終了したタイミングで発火する(バフ・デバフの持続ターン減算などが購読する)
    public event Action<CharacterStatus> TurnEnded;

    // 現在のゲージ状態から1手進め、行動するキャラを確定する(アビリティ選択などの処理自体は行わない)。
    // UpcomingTurnsの更新(Viewのターンノード消化)はここでは行わず、EndTurnまで遅延させる。
    public CharacterStatus AdvanceTurn()
    {
        var actedNode = _turnOrderCalculator.Advance(_characters);
        return actedNode.Actor;
    }

    // 行動キャラの手番終了を通知する(呼び出し元は、そのキャラの行動が完全に終わったタイミングで呼ぶ想定)。
    // UpcomingTurnsの更新もここで行うため、Viewのターンノード消化は「行動が完了した後」に発生する。
    public void EndTurn(CharacterStatus actor)
    {
        _extraTurnActor.Value = null;
        TurnEnded?.Invoke(actor);
        RefreshUpcomingTurns();
    }

    // actorの追加ターンが始まったことを公開する(D-221・D-223)。手番は続いているので、TurnEndedは発火せず、先読みもゲージも触らない
    public void BeginExtraTurn(CharacterStatus actor)
    {
        _extraTurnActor.Value = actor;
    }

    void RefreshUpcomingTurns()
    {
        _upcomingTurns.Value = _turnOrderCalculator.Simulate(_characters, DefaultPreviewCount);
    }

    // ターン順ストリップの演出開始/終了をViewから通知してもらう
    public void NotifyTurnDisplayReady(bool isReady)
    {
        _isTurnDisplayReady.Value = isReady;
    }
}