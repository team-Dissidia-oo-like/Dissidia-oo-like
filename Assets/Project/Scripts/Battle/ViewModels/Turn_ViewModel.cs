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
        ExtraTurnActor = turnManager.ExtraTurnActor;
        UpcomingOrderChanged = turnManager.UpcomingOrderChanged;
    }

    public ReadOnlyReactiveProperty<IReadOnlyList<TurnNode>> UpcomingTurns { get; }

    // 手番の途中で行動順が変わったときの新しい並び(先頭は今の行動者)。ターン順ストリップのアイコンを並び替える演出に使う
    public Observable<IReadOnlyList<TurnNode>> UpcomingOrderChanged { get; }

    // 追加ターン中の本人(追加ターンでなければnull)。ターン順ストリップの先頭ノードに印を出すのに使う
    public ReadOnlyReactiveProperty<CharacterStatus> ExtraTurnActor { get; }

    // ターン順ストリップの演出開始/終了をViewから受け取り、TurnManagerへ中継する
    public void NotifyTurnDisplayReady(bool isReady)
    {
        _turnManager.NotifyTurnDisplayReady(isReady);
    }
}
