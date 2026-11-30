using System;
using System.Collections.Generic;
using R3;

// State A(アビリティ+敵ターゲット選択中、通常はこちら): アビリティカーソル・敵ターゲットカーソルの2つを同時に保持する。
// Up/Downは常にアビリティカーソルのみを動かす。Leftを押している間はアビリティの詳細説明を表示する状態(IsShowingAbilityDetail)になる。
// Rightを押している間はバフ・デバフの確認画面を出す状態(IsInspectingStatus)になり、その間はUp/Down・Fire・Q/Eを無視する
// (確認画面の操作はStatusInspectCursorSystemが受ける)。確認するかどうかをここで決めるのは、同じMoveValueの通知の中で
// アビリティカーソルが動いてしまわないようにするため(D-183)。
// Fireは両カーソルの現在地をまとめてBattleMenuManager.Confirmに渡す(SingleAllyの場合はState Bへ遷移する)。
//
// State B(味方ターゲット選択中、SingleAlly確定後のみ発生): 味方ターゲットカーソルのみが有効になる。
// Up/Downでカーソル移動、Fireで確定(ConfirmAlly)、CancelでState Aに戻る(CancelAllySelect)。
//
// Q/Eは、State A/Bのどちらでも、常に敵ターゲットカーソルを直接動かす追加ショートカット。
public class BattleCursorSystem
{
    public BattleCursorSystem(BattleInput battleInput, BattleMenuManager battleMenuManager)
    {
        _battleMenuManager = battleMenuManager;

        battleMenuManager.AbilitySelectElements.Subscribe(elements =>
        {
            _abilityMaxIndex = elements.Count - 1;
            _abilityCursorIndex.Value = 0;
            UpdateHeldKeyStates();
        });
        battleMenuManager.IsSelectingAlly.Subscribe(_ => UpdateHeldKeyStates());
        battleMenuManager.EnemyTargetSelectElements.Subscribe(elements =>
        {
            _enemyTargetMaxIndex = elements.Count - 1;
            _enemyTargetCursorIndex.Value = 0;
        });
        battleMenuManager.AllyTargetSelectElements.Subscribe(elements =>
        {
            _allyTargetMaxIndex = elements.Count - 1;
            _allyTargetCursorIndex.Value = 0;
        });

        battleInput.MoveValue.Subscribe(OnMove);
        battleInput.OnFireEvent.Subscribe(_ => OnFire());
        battleInput.OnCancelEvent.Subscribe(_ => battleMenuManager.CancelAllySelect());
        battleInput.OnEnemyTargetShortcutEvent.Subscribe(MoveEnemyTarget);
    }

    readonly BattleMenuManager _battleMenuManager;

    readonly ReactiveProperty<int> _abilityCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> AbilityCursorIndex => _abilityCursorIndex;

    readonly ReactiveProperty<int> _enemyTargetCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> EnemyTargetCursorIndex => _enemyTargetCursorIndex;

    readonly ReactiveProperty<int> _allyTargetCursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> AllyTargetCursorIndex => _allyTargetCursorIndex;

    // 入力でカーソル位置が実際に変わったときだけ流す。画面遷移や一覧の更新での位置のリセットでは流さない(敵ターゲットのQ/Eは別扱い)
    readonly Subject<Unit> _onCursorMoved = new();
    public Observable<Unit> OnCursorMoved => _onCursorMoved;

    // アビリティ選択中にQ/Eを押したとき流す(敵が1体で動かないときも流す)
    readonly Subject<Unit> _onEnemyTargetShortcut = new();
    public Observable<Unit> OnEnemyTargetShortcut => _onEnemyTargetShortcut;

    // アビリティの詳細説明を表示すべき状態か。Leftを押している・State A・アビリティ一覧が1件以上、のすべてを満たすときtrue
    readonly ReactiveProperty<bool> _isShowingAbilityDetail = new(false);
    public ReadOnlyReactiveProperty<bool> IsShowingAbilityDetail => _isShowingAbilityDetail;

    // バフ・デバフの確認画面を出すべき状態か。Rightを押している・State A・アビリティ一覧が1件以上、のすべてを満たすときtrue
    readonly ReactiveProperty<bool> _isInspectingStatus = new(false);
    public ReadOnlyReactiveProperty<bool> IsInspectingStatus => _isInspectingStatus;

    // 直近のMove入力でLeft/Rightが押されているか。State遷移や一覧の更新時にも表示状態を計算し直すため保持しておく
    bool _isLeftPressed;
    bool _isRightPressed;

    int _abilityMaxIndex = -1;
    int _enemyTargetMaxIndex = -1;
    int _allyTargetMaxIndex = -1;

    // 前回のMove入力での上下方向(-1=上, 1=下, 0=なし)。上下が新たに押されたときだけカーソルを動かすために使う
    int _previousVertical;

    void OnMove(Dictionary<Vector, bool> moveVector)
    {
        int vertical = 0;
        if (moveVector[Vector.Up]) vertical = -1;
        else if (moveVector[Vector.Down]) vertical = 1;

        // WASDは合成入力のため、左右キーの押下・解放でもOnMoveが呼ばれる。上下を押したまま左右を操作しただけで
        // カーソルが再度動かないよう、上下方向が前回から変化したときだけ移動量として扱う
        int i = vertical != _previousVertical ? vertical : 0;
        _previousVertical = vertical;

        _isLeftPressed = moveVector[Vector.Left];
        _isRightPressed = moveVector[Vector.Right];
        UpdateHeldKeyStates();

        // 確認中はアビリティ側を動かさない。前回値(_previousVertical)は上で更新済みなので、Wを押したままDを離しても動かない
        if (_isInspectingStatus.Value) return;

        if (_battleMenuManager.IsSelectingAlly.CurrentValue)
        {
            if (i == 0) return;
            MoveCursor(_allyTargetCursorIndex, i, _allyTargetMaxIndex);
            return;
        }

        if (i == 0) return;

        MoveCursor(_abilityCursorIndex, i, _abilityMaxIndex);
    }

    void MoveCursor(ReactiveProperty<int> cursorIndex, int delta, int maxIndex)
    {
        int next = Clamp(cursorIndex.Value, delta, maxIndex);
        if (next == cursorIndex.Value) return;
        cursorIndex.Value = next;
        _onCursorMoved.OnNext(Unit.Default);
    }

    void OnFire()
    {
        if (_isInspectingStatus.Value) return;

        if (_battleMenuManager.IsSelectingAlly.CurrentValue)
        {
            _battleMenuManager.ConfirmAlly(_allyTargetCursorIndex.Value);
        }
        else
        {
            _battleMenuManager.Confirm(_abilityCursorIndex.Value, _enemyTargetCursorIndex.Value);
        }
    }

    void MoveEnemyTarget(int delta)
    {
        if (_isInspectingStatus.Value) return;
        _enemyTargetCursorIndex.Value = Clamp(_enemyTargetCursorIndex.Value, delta, _enemyTargetMaxIndex);
        // 一覧が空(味方の手番でない)ときは流さない
        if (_abilityMaxIndex >= 0) _onEnemyTargetShortcut.OnNext(Unit.Default);
    }

    // 押しっぱなしのLeft/Rightに対応する状態(詳細説明・確認画面)を計算し直す。どちらもState Aで一覧があるときだけ
    void UpdateHeldKeyStates()
    {
        bool canShow = !_battleMenuManager.IsSelectingAlly.CurrentValue && _abilityMaxIndex >= 0;
        _isInspectingStatus.Value = _isRightPressed && canShow;
        _isShowingAbilityDetail.Value = _isLeftPressed && canShow && !_isInspectingStatus.Value;
    }

    static int Clamp(int current, int delta, int maxIndex) =>
        maxIndex < 0 ? current : Math.Clamp(current + delta, 0, maxIndex);
}
