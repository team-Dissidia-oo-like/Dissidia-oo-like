using UnityEngine;

// アビリティモーションの再生を担当するView。プレハブのModel子オブジェクト(Animatorと同一GameObject)にアタッチする。
// FieldCharacter_ParentViewから呼ばれてAnimator再生を開始し、クリップに配置したAnimationEventから
// OnHit/OnMotionEndを呼んでもらうことで、AbilityMotionStateへヒット・再生終了を通知する。
public class AbilityMotion_ChildView : MonoBehaviour
{
    Animator _animator;
    AbilityMotionState _abilityMotionState;

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // FieldCharacter_ParentViewがAbilityMotionState.OnMotionRequested受信時に呼ぶ
    public void Play(AbilityMotionState abilityMotionState, string motionStateName)
    {
        _abilityMotionState = abilityMotionState;
        _animator.Play(motionStateName);
    }

    // AnimationEventから呼ぶ(引数なし、1ヒットごとに1回)
    public void OnHit()
    {
        _abilityMotionState?.NotifyHit();
    }

    // AnimationEventから呼ぶ(引数なし、再生終了時に1回)
    public void OnMotionEnd()
    {
        _abilityMotionState?.NotifyMotionFinished();
    }
}
