using Cysharp.Threading.Tasks;
using UnityEngine;

// トラップの演出プレハブに付けるView。FieldCharacter_ParentViewが対象の位置に生成し、Bindで渡す。
// 全体のトラップでは対象の数だけ生成されるが、当たり・終了を通知するのは1つだけ(notifiesをtrueで渡されたもの)。
// 通知はアビリティのクリップのOnHit/OnMotionEndと同じ約束で、ヒットの数はトラップの攻撃回数と一致させる(D-159)。
public class TrapEffect_View : MonoBehaviour
{
    [SerializeField] float[] _hitSeconds = { 0.6f }; // 生成から何秒後に当たりを通知するか(トラップの攻撃回数と同じ数だけ並べる)
    [SerializeField] float _endSeconds = 1.5f;       // 生成から何秒後に終了を通知し、自分を消すか(最後の当たりより後にする)

    // notifies: trueなら当たり・終了をabilityMotionStateへ通知する。falseなら見た目だけで、_endSeconds後に消えるだけ
    public void Bind(AbilityMotionState abilityMotionState, bool notifies)
    {
        RunAsync(abilityMotionState, notifies).Forget();
    }

    async UniTaskVoid RunAsync(AbilityMotionState abilityMotionState, bool notifies)
    {
        var token = this.GetCancellationTokenOnDestroy();
        var elapsed = 0f;
        foreach (var hitSecond in _hitSeconds)
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(Mathf.Max(0f, hitSecond - elapsed)), cancellationToken: token);
            elapsed = Mathf.Max(elapsed, hitSecond);
            if (notifies) abilityMotionState.NotifyHit();
        }
        await UniTask.Delay(System.TimeSpan.FromSeconds(Mathf.Max(0f, _endSeconds - elapsed)), cancellationToken: token);
        if (notifies) abilityMotionState.NotifyMotionFinished();
        Destroy(gameObject);
    }
}
