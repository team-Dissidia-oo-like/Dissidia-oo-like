using UnityEngine;

// 戦闘開始演出における入場モーション(味方のジャンプ入場)・咆哮モーション(敵)の再生を担当するView。
// AbilityMotion_ChildViewと同じく、キャラクタープレハブのAnimatorと同一GameObjectにアタッチする。
// 演出全体の進行タイミングはTimeline(BattleIntroDirector)が持つため、このクラスは
// 「指定されたStateを再生する」だけを担当し、再生完了を待つ手段は提供しない。
public class EntryMotion_ChildView : MonoBehaviour
{
    static readonly int JumpInStateHash = Animator.StringToHash("JumpIn");
    static readonly int RoarStateHash = Animator.StringToHash("Roar");

    static readonly MatchTargetWeightMask JumpInMatchWeightMask = new(new Vector3(1f, 0f, 1f), 0f); // 着地先のXZのみを一致させ、Y(ジャンプの上下動)とRotationはモーション側の動きをそのまま活かす

    Animator _animator;
    Vector3 _jumpInTargetPosition; // MatchTargetで実際に着地させたいワールド座標(スロット位置)

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // FieldCharacter_ParentViewが味方の入場時(Timeline上のAllyEntryシグナル)に呼ぶ。
    // targetWorldPositionには実際に着地させたいスロット位置(ワールド座標)を渡す。
    // クリップ側にRoot Motionがある場合、MatchTargetでその移動距離とスロット間距離のズレを吸収する
    public void PlayJumpIn(Vector3 targetWorldPosition)
    {
        _jumpInTargetPosition = targetWorldPosition;
        Play(JumpInStateHash);
    }

    // FieldCharacter_ParentViewが敵の咆哮時(Timeline上のEnemyRoarシグナル)に呼ぶ
    public void PlayRoar()
    {
        Play(RoarStateHash);
    }

    // 指定ステートを再生する。ステートがAnimatorにまだ存在しない場合(AnimationClip未作成)は何もしない
    void Play(int stateHash)
    {
        if (!_animator.HasState(0, stateHash)) return;

        _animator.Play(stateHash);
    }

    // Apply Root Motionが有効なAnimatorに対してUnityが毎フレーム呼ぶ。JumpIn再生中のみ実際に移動・回転を適用し、
    // それ以外のモーション(アビリティモーション等)は無視することで、他クリップに偶然含まれるRoot Motionカーブの
    // 影響を受けないようにする。JumpIn再生中はMatchTargetで_jumpInTargetPositionへ必ず着地するよう補正する
    void OnAnimatorMove()
    {
        var stateInfo = _animator.GetCurrentAnimatorStateInfo(0);
        if (!stateInfo.IsName("JumpIn")) return;

        if (!_animator.isMatchingTarget && stateInfo.normalizedTime < 1f)
        {
            _animator.MatchTarget(_jumpInTargetPosition, transform.rotation, AvatarTarget.Root,
                JumpInMatchWeightMask, startNormalizedTime: 0f, targetNormalizedTime: 0.9f);
        }

        transform.position += _animator.deltaPosition;
        transform.rotation *= _animator.deltaRotation;
    }
}
