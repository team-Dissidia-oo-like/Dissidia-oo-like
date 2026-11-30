using UnityEngine;

// 戦闘開始演出における入場モーション(味方のジャンプ入場)・咆哮モーション(敵)の再生を担当するView。
// AbilityMotion_ChildViewと同じく、キャラクタープレハブのAnimatorと同一GameObjectにアタッチする。
// 演出全体の進行タイミングはTimeline(BattleIntroDirector)が持つため、このクラスは
// 「指定されたStateを再生する」だけを担当し、再生完了を待つ手段は提供しない。
// 入場時の座標移動はモーション側のRoot Motionではなく、FieldCharacter_ParentViewがキャラクターの
// ルートTransformに対してDOTweenで行う(このクラスが乗っているのは子のModelオブジェクトのため、
// ここで動かすとルートとの座標がずれてしまう)。
public class EntryMotion_ChildView : MonoBehaviour
{
    static readonly int JumpInStateHash = Animator.StringToHash("JumpIn");
    static readonly int RoarStateHash = Animator.StringToHash("Roar");

    [SerializeField] SeId _roarSe; // 咆哮と同時に鳴らすSE。Noneなら鳴らさない(トライオンのプレハブだけに設定する)
    public SeId RoarSe => _roarSe;

    Animator _animator;

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // FieldCharacter_ParentViewが味方の入場時(Timeline上のAllyEntryシグナル)に呼ぶ
    public void PlayJumpIn()
    {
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
}
