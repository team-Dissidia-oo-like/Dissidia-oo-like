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

    Animator _animator;
    UniTaskCompletionSource _jumpInFinishedTcs;
    UniTaskCompletionSource _roarFinishedTcs;
    bool _isApplyingJumpInRootMotion; // JumpIn再生中のみtrue。アビリティモーション等、他のクリップに偶然含まれるRoot Motionカーブは無視する

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // FieldCharacter_ParentViewが味方の入場時に呼ぶ。OnJumpInEndが呼ばれるまで完了しない
    // (Root Motionによる移動を含むモーションのため、移動完了=モーション再生完了として扱う)
    public UniTask PlayJumpInAsync()
    {
        _jumpInFinishedTcs = new UniTaskCompletionSource();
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
    // 影響を受けないようにする
    void OnAnimatorMove()
    {
        if (!_isApplyingJumpInRootMotion) return;

        transform.position += _animator.deltaPosition;
        transform.rotation *= _animator.deltaRotation;
    }
}
