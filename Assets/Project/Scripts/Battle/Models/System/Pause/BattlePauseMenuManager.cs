using R3;

// ポーズメニューの画面状態を表す。Main(リタイア/戻る)からMainで「リタイア」を確定すると
// RetireConfirm(リタイアの最終確認、レビュー指摘により追加)へ遷移する。
public enum BattlePauseMenuState
{
    Main,
    RetireConfirm,
}

// ポーズメニューの画面状態(Main/RetireConfirm)とカーソル位置・確定処理を管理するクラス。
// カーソル位置は0/1のみで管理し、どちらの項目を指すかはStateによって解釈が変わる
// (Main: 0=リタイア/1=戻る、RetireConfirm: 0=リタイアする/1=戻る)。
// どちらの画面でも「戦闘を中断しない側」を必ずindex1に統一しているため、
// 状態遷移時のカーソルリセット先は常に1で揃う。
public class BattlePauseMenuManager
{
    public BattlePauseMenuManager(BattlePauseState battlePauseState, BattleRetireService battleRetireService)
    {
        _battlePauseState = battlePauseState;
        _battleRetireService = battleRetireService;

        // 一時停止が始まるたび、必ずMain/戻る(安全な選択肢)にリセットする。
        // 直前の状態が既にMain/1だった場合、ReactiveProperty側では値が変化しないため
        // 購読先に通知されない。BattleInput.OnMoveのDictionary更新と同様の理由でForceNotifyする
        battlePauseState.IsPaused.Subscribe(isPaused =>
        {
            if (!isPaused) return;
            _state.Value = BattlePauseMenuState.Main;
            _state.ForceNotify();
            _cursorIndex.Value = 1;
            _cursorIndex.ForceNotify();
        });
    }

    readonly BattlePauseState _battlePauseState;
    readonly BattleRetireService _battleRetireService;

    readonly ReactiveProperty<BattlePauseMenuState> _state = new(BattlePauseMenuState.Main);
    public ReadOnlyReactiveProperty<BattlePauseMenuState> State => _state;

    readonly ReactiveProperty<int> _cursorIndex = new(1);
    public ReadOnlyReactiveProperty<int> CursorIndex => _cursorIndex;

    // カーソルが動いたとき流す
    readonly Subject<Unit> _onCursorMoved = new();
    public Observable<Unit> OnCursorMoved => _onCursorMoved;

    // 確定入力を受けたとき流す
    readonly Subject<Unit> _onConfirmed = new();
    public Observable<Unit> OnConfirmed => _onConfirmed;

    // キャンセル入力を受けたとき流す
    readonly Subject<Unit> _onCanceled = new();
    public Observable<Unit> OnCanceled => _onCanceled;

    // BattlePauseCursorSystem.OnPauseMoveEventから呼ばれる。項目が2件のみのため、deltaの符号に関わらず反転させる
    public void MoveCursor(int delta)
    {
        _cursorIndex.Value = _cursorIndex.Value == 0 ? 1 : 0;
        _onCursorMoved.OnNext(Unit.Default);
    }

    // BattlePauseCursorSystem.OnPauseConfirmEventから呼ばれる
    public void Confirm()
    {
        _onConfirmed.OnNext(Unit.Default);
        if (_state.Value == BattlePauseMenuState.Main)
        {
            if (_cursorIndex.Value == 0)
            {
                // 「リタイア」確定: 即座にリタイアせず最終確認へ進む
                _state.Value = BattlePauseMenuState.RetireConfirm;
                _cursorIndex.Value = 1;
            }
            else
            {
                _battlePauseState.Resume();
            }
        }
        else
        {
            if (_cursorIndex.Value == 0)
            {
                _battleRetireService.Retire();
            }
            else
            {
                _state.Value = BattlePauseMenuState.Main;
                _cursorIndex.Value = 1;
            }
        }
    }

    // BattlePauseCursorSystem.OnPauseCancelEvent(ポーズ中のEscキー入力)から呼ばれる
    public void Cancel()
    {
        _onCanceled.OnNext(Unit.Default);
        if (_state.Value == BattlePauseMenuState.RetireConfirm)
        {
            _state.Value = BattlePauseMenuState.Main;
            _cursorIndex.Value = 1;
        }
        else
        {
            _battlePauseState.Resume();
        }
    }
}
