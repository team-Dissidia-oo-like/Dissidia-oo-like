using R3;

// 戦闘開始時のキャラクター出現演出(FieldCharacter_ParentView)が完了したかどうかを保持する。
// BattleLoopはこれがtrueになるまで最初のターン進行を待機し、Turn/AllyStatus等のViewはこれを購読して表示を開始する。
public class BattleIntroState
{
    readonly ReactiveProperty<bool> _isFinished = new(false);
    public ReadOnlyReactiveProperty<bool> IsFinished => _isFinished;

    // FieldCharacter_ParentViewが出現演出完了時に呼ぶ
    public void NotifyFinished() => _isFinished.Value = true;
}
