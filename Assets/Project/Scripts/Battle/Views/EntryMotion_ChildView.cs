using Cysharp.Threading.Tasks;
using UnityEngine;

// 戦闘開始演出における入場モーション(味方のジャンプ入場)・咆哮モーション(敵)の再生を担当するView。
// AbilityMotion_ChildViewと同じくPlayerCube.prefab/EnemyCube.prefabのModel子オブジェクト(Animatorと同一GameObject)にアタッチする。
// ジャンプ入場・咆哮いずれのAnimationClipも本チケット時点では未作成(Blenderで別途作成予定)のため、
// AnimatorのState名を再生する呼び出し口のみを提供する。
public class EntryMotion_ChildView : MonoBehaviour
{
    Animator _animator;
    UniTaskCompletionSource _roarFinishedTcs;

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // FieldCharacter_ParentViewが味方の移動Tween開始と同時に呼ぶ(完了を待たない)
    public void PlayJumpIn()
    {
        _animator.Play("JumpIn");
    }

    // FieldCharacter_ParentViewが敵の咆哮モーション再生時に呼ぶ。OnRoarEndが呼ばれるまで完了しない
    public UniTask PlayRoarAsync()
    {
        _roarFinishedTcs = new UniTaskCompletionSource();
        _animator.Play("Roar");
        return _roarFinishedTcs.Task;
    }

    // AnimationEventから呼ぶ(引数なし、咆哮モーション再生終了時に1回)
    public void OnRoarEnd()
    {
        _roarFinishedTcs?.TrySetResult();
    }
}
