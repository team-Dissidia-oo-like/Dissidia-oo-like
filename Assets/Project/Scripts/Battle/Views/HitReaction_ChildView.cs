using UnityEngine;

// 被弾・戦闘不能のモーションを再生するView。AbilityMotion_ChildViewと同じく、キャラクタープレハブのAnimatorと同一GameObjectにアタッチする。
// 当たりの通知(AbilityMotionState.OnHit)を受けたFieldCharacter_ParentViewが、対象のHPを見てどちらかを呼ぶ(D-158)。
// ステート名は全キャラ共通で固定。AnimatorControllerにそのステートが無いモデル(今の敵・既定の味方)では何もしない。
public class HitReaction_ChildView : MonoBehaviour
{
    static readonly int DamagedStateHash = Animator.StringToHash("Damaged");
    static readonly int DownStateHash = Animator.StringToHash("Down");
    const int BaseLayer = 0;

    Animator _animator;
    bool _isDown; // 戦闘不能のモーションを再生した後はtrue。以降の当たりでは何もしない(起き上がらない)

    void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // 当たったがHPが残っているときに呼ぶ。被弾のモーション中でも中断して頭から再生し直す
    public void PlayDamaged()
    {
        if (_isDown) return;
        Play(DamagedStateHash);
    }

    // その当たりでHPが0になったときに呼ぶ。再生後は倒れたまま、以降の呼び出しを無視する
    public void PlayDown()
    {
        if (_isDown) return;
        _isDown = true;
        Play(DownStateHash);
    }

    void Play(int stateHash)
    {
        if (_animator == null || !_animator.HasState(BaseLayer, stateHash)) return;
        _animator.Play(stateHash, BaseLayer, 0f);
    }
}
