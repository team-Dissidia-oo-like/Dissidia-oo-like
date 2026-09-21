using Cysharp.Threading.Tasks;
using UnityEngine;

// 戦闘開始演出における入場モーション(味方のジャンプ入場。移動そのものもRoot Motionでこのモーションに含める)・
// 咆哮モーション(敵)の再生を担当するView。AbilityMotion_ChildViewと同じく
// PlayerCube.prefab/EnemyCube.prefabのModel子オブジェクト(Animatorと同一GameObject)にアタッチする。
// ジャンプ入場・咆哮いずれのAnimationClipも本チケット時点では未作成(Blenderで別途作成予定)のため、
// AnimatorのState名を再生する呼び出し口のみを提供する。
public class EntryMotion_ChildView : MonoBehaviour
{
    static readonly int JumpInStateHash = Animator.StringToHash("JumpIn");
    static readonly int RoarStateHash = Animator.StringToHash("Roar");

    static readonly MatchTargetWeightMask JumpInMatchWeightMask = new(new Vector3(1f, 0f, 1f), 0f); // 着地先のXZのみを一致させ、Y(ジャンプの上下動)とRotationはモーション側の動きをそのまま活かす

    Animator _animator;
    UniTaskCompletionSource _jumpInFinishedTcs;
    UniTaskCompletionSource _roarFinishedTcs;
    bool _isApplyingJumpInRootMotion; // JumpIn再生中のみtrue。アビリティモーション等、他のクリップに偶然含まれるRoot Motionカーブは無視する
    Vector3 _jumpInTargetPosition; // MatchTargetで実際に着地させたいワールド座標(スロット位置)

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // FieldCharacter_ParentViewが味方の入場時に呼ぶ。OnJumpInEndが呼ばれるまで完了しない
    // (Root Motionによる移動を含むモーションのため、移動完了=モーション再生完了として扱う)。
    // targetWorldPositionには実際に着地させたいスロット位置(ワールド座標)を渡す。MatchTargetで
    // モーション側のRoot Motionの誤差(クリップの移動距離とスロット間距離のズレ)を吸収し、
    // 再生終了時に必ずこの座標へ着地するようにする
    public UniTask PlayJumpInAsync(Vector3 targetWorldPosition)
    {
        _jumpInFinishedTcs = new UniTaskCompletionSource();
        _jumpInTargetPosition = targetWorldPosition;
        Debug.Log(_jumpInTargetPosition);
        _isApplyingJumpInRootMotion = true;
        return PlayAsync(JumpInStateHash, _jumpInFinishedTcs);
    }

    // FieldCharacter_ParentViewが敵の咆哮モーション再生時に呼ぶ。OnRoarEndが呼ばれるまで完了しない
    public UniTask PlayRoarAsync()
    {
        _roarFinishedTcs = new UniTaskCompletionSource();
        return PlayAsync(RoarStateHash, _roarFinishedTcs);
    }

    // 指定ステートを再生し、完了を待つUniTaskを返す。
    // ステートがAnimatorにまだ存在しない場合(AnimationClip未作成)は、AnimationEventが永久に発火せず
    // 演出全体がハングしてしまうため、即座に完了扱いにする
    UniTask PlayAsync(int stateHash, UniTaskCompletionSource tcs)
    {
        if (!_animator.HasState(0, stateHash))
        {
            tcs.TrySetResult();
            return tcs.Task;
        }

        _animator.Play(stateHash);
        return tcs.Task;
    }

    // AnimationEventから呼ぶ(引数なし、ジャンプ入場モーション再生終了時に1回)
    public void OnJumpInEnd()
    {
        _isApplyingJumpInRootMotion = false;
        _jumpInFinishedTcs?.TrySetResult();
    }

    // AnimationEventから呼ぶ(引数なし、咆哮モーション再生終了時に1回)
    public void OnRoarEnd()
    {
        _roarFinishedTcs?.TrySetResult();
    }

    // Apply Root Motionが有効なAnimatorに対してUnityが毎フレーム呼ぶ。JumpIn再生中のみ実際に移動・回転を適用し、
    // それ以外のモーション(アビリティモーション等)は無視することで、他クリップに偶然含まれるRoot Motionカーブの
    // 影響を受けないようにする。JumpIn再生中はMatchTargetで_jumpInTargetPositionへ必ず着地するよう補正する
    void OnAnimatorMove()
    {
        if (!_isApplyingJumpInRootMotion) return;

        if (!_animator.isMatchingTarget)
        {
            var stateInfo = _animator.GetCurrentAnimatorStateInfo(0);
            if (stateInfo.IsName("JumpIn") && stateInfo.normalizedTime < 1f)
            {
                _animator.MatchTarget(_jumpInTargetPosition, transform.rotation, AvatarTarget.Root,
                    JumpInMatchWeightMask, startNormalizedTime:0f,  targetNormalizedTime:0.9f);
            }
        }

        transform.position += _animator.deltaPosition;
        transform.rotation *= _animator.deltaRotation;
    }
}
