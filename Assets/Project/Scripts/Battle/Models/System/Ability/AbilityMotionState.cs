using R3;

// アビリティ実行時のモーション再生要求と、View側の進行通知を仲介する。
// BattleLoopはRequestMotionでモーション再生を要求し、OnMotionFinishedの発火を待ってから次のターンへ進む。
// モーション再生を担当するView側はOnMotionRequestedを購読して再生を開始し、
// 各ヒット・再生終了のAnimationEventからNotifyHit/NotifyMotionFinishedを呼ぶ。
public class AbilityMotionState
{
    readonly Subject<AbilityMotionRequest> _onMotionRequested = new();
    public Observable<AbilityMotionRequest> OnMotionRequested => _onMotionRequested;

    readonly Subject<int> _onHit = new();
    public Observable<int> OnHit => _onHit;

    readonly Subject<int> _onMotionFinished = new();
    public Observable<int> OnMotionFinished => _onMotionFinished;

    // AbilityExecutorがアビリティ実行後に呼ぶ
    public void RequestMotion(AbilityMotionRequest request) => _onMotionRequested.OnNext(request);

    // モーション再生View側が1ヒットのAnimationEventで呼ぶ
    public void NotifyHit(int damage) => _onHit.OnNext(damage);

    // モーション再生View側が再生終了のAnimationEventで呼ぶ
    public void NotifyMotionFinished(int totalDamage) => _onMotionFinished.OnNext(totalDamage);
}

// モーション再生に必要な最小情報。ヒットごとの威力は常に同一値のため、
// リストではなく「1発あたりダメージ×回数」で表現する(複数対象の場合は全対象合算値)
public readonly struct AbilityMotionRequest
{
    public readonly string MotionStateName;
    public readonly int DamagePerHit;
    public readonly int AttackCount;

    public AbilityMotionRequest(string motionStateName, int damagePerHit, int attackCount)
    {
        MotionStateName = motionStateName;
        DamagePerHit = damagePerHit;
        AttackCount = attackCount;
    }
}
