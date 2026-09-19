using UnityEngine;

// 敵ギミック「HPストッパー」の解除条件を表す抽象ScriptableObject基底クラス。
// [CreateAssetMenu]は付けず、実際にアセットとして作成されるのは派生クラス側のみ(StatusEffectDataAssetと同じ方針)。
public abstract class HpStopperReleaseCondition : ScriptableObject
{
    // 受けた攻撃の情報を見て、解除条件を満たしていればtrueを返す。HpStopperが被弾のたびに呼ぶ。
    // 状態の書き換えは行わない純粋な判定メソッドとして実装すること(実際に解除予約を立てるかどうかはHpStopper側が制御する)
    public abstract bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack);
}
