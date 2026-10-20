using UnityEngine;

// かばうモーションを再生するView(D-189)。HitReaction_ChildViewと同じく、キャラクタープレハブのAnimatorと同一GameObjectにアタッチする
// (かばうを付けるキャラ=騎士のモデルだけ)。移動はルートTransformを持つFieldCharacter_ParentViewの担当で、このクラスは再生だけ。
// 受けの構えのループ(CoverGuard)へはAnimatorControllerの遷移で入る(CoverIn・CoverHitの再生後)。CoverOutの後はNeutralへ戻る。
// Animatorにそのステートが無いモデルでは何もしない。
public class CoverMotion_ChildView : MonoBehaviour
{
    static readonly int CoverInStateHash = Animator.StringToHash("CoverIn");
    static readonly int CoverHitStateHash = Animator.StringToHash("CoverHit");
    static readonly int CoverOutStateHash = Animator.StringToHash("CoverOut");
    const int BaseLayer = 0;

    Animator _animator;

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // かばう味方の前へ動き出すときに呼ぶ。受けの構えに入る
    public void PlayIn() => Play(CoverInStateHash);

    // かばっている間の当たりで、HPが残っているときに呼ぶ。受けて押される動きを頭から再生し直す
    public void PlayHit() => Play(CoverHitStateHash);

    // 攻撃側のモーションが終わり、元の位置へ戻り始めるときに呼ぶ。構えを解いて担ぎ直す
    public void PlayOut() => Play(CoverOutStateHash);

    void Play(int stateHash)
    {
        if (_animator == null || !_animator.HasState(BaseLayer, stateHash)) return;
        _animator.Play(stateHash, BaseLayer, 0f);
    }
}
