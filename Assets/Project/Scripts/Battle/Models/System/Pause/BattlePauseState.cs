using R3;
using UnityEngine;

// 戦闘の一時停止状態を保持し、一時停止/再開に伴う副作用(Time.timeScaleの切り替え、
// BattleInputの入力ActionMap切り替え)を一手に引き受けるクラス。
// Time.timeScale = 0にするだけでDOTween/Animator/UniTask.Delayが連動して停止するため、
// BattleLoop等の戦闘進行ロジックには変更を加えない([ポーズ画面]機能ページ参照)。
public class BattlePauseState
{
    public BattlePauseState(BattleInput battleInput)
    {
        _battleInput = battleInput;
    }

    readonly BattleInput _battleInput;

    readonly ReactiveProperty<bool> _isPaused = new(false);
    public ReadOnlyReactiveProperty<bool> IsPaused => _isPaused;

    // Escキー押下(味方ターゲット選択中でない場合のみ)に呼ばれる想定
    public void Pause()
    {
        if (_isPaused.Value) return;

        _isPaused.Value = true;
        Time.timeScale = 0f;
        _battleInput.SetPaused(true);
    }

    // ポーズメニューで「戻る」確定時、またはポーズ中のCancel入力時に呼ばれる想定
    public void Resume()
    {
        if (!_isPaused.Value) return;

        _isPaused.Value = false;
        Time.timeScale = 1f;
        _battleInput.SetPaused(false);
    }
}
