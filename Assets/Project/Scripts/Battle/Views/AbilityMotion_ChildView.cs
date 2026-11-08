using System;
using UnityEngine;

// アビリティモーションの再生を担当するView。プレハブのModel子オブジェクト(Animatorと同一GameObject)にアタッチする。
// FieldCharacter_ParentViewから呼ばれてAnimator再生を開始し、クリップに配置したAnimationEventから
// OnHit/OnApproachTarget/OnMotionEndを呼んでもらうことで、AbilityMotionStateへヒット・再生終了を通知する。
// 移動と元の位置への戻しはルートTransformを持つFieldCharacter_ParentViewの担当で、このクラスはタイミングを伝えるだけ(D-147)。
public class AbilityMotion_ChildView : MonoBehaviour
{
    Animator _animator;
    AbilityMotionState _abilityMotionState;
    Action<float> _onApproachTarget;
    Action _onMotionEnd;

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // FieldCharacter_ParentViewがAbilityMotionState.OnMotionRequested受信時に呼ぶ。
    // onApproachTarget: 移動のAnimationEventを受けたときに呼ぶ(引数は移動にかける秒数)
    // onMotionEnd: 再生終了時、NotifyMotionFinishedより前に呼ぶ(元の位置へ戻すため)
    public void Play(AbilityMotionState abilityMotionState, string motionStateName, Action<float> onApproachTarget = null, Action onMotionEnd = null)
    {
        _abilityMotionState = abilityMotionState;
        _onApproachTarget = onApproachTarget;
        _onMotionEnd = onMotionEnd;
        // 時刻を0で指定して、同じステートを再生中でも最初から再生し直す(時刻を省くと、再生中の同じステートへのPlayは無視される)。
        // 追撃では、1回目のOnMotionEnd(最後から1つ手前のフレーム)の直後に同じステートを要求するため
        _animator.Play(motionStateName, 0, 0f);
    }

    // AnimationEventから呼ぶ(引数なし、1ヒットごとに1回)
    public void OnHit()
    {
        _abilityMotionState?.NotifyHit();
    }

    // AnimationEventから呼ぶ(引数なし)。アビリティの追加効果(奪取・入れ替えなど)をこの瞬間に発動させる(D-168)
    public void OnApplyAdditionalEffect()
    {
        _abilityMotionState?.NotifyAdditionalEffect();
    }

    // AnimationEventから呼ぶ(float引数=移動にかける秒数)。狙う相手の手前へ移動を始める
    public void OnApproachTarget(float seconds)
    {
        _onApproachTarget?.Invoke(seconds);
    }

    // AnimationEventから呼ぶ(引数なし、再生終了時に1回)。
    // 元の位置へ戻してから終了を通知する(通知が次の手番を進める合図のため、順番を逆にしない。D-149)
    public void OnMotionEnd()
    {
        var onMotionEnd = _onMotionEnd;
        _onApproachTarget = null;
        _onMotionEnd = null;
        onMotionEnd?.Invoke();

        _abilityMotionState?.NotifyMotionFinished();
    }
}
