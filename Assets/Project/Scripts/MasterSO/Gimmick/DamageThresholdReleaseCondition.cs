using UnityEngine;

// 1回の攻撃でこの敵が受けたダメージの合計が指定値以上なら解除する解除条件。
// ダメージはHPストッパーで止められた分も含めた計算上の値(HpStopperAttackInfo.TotalDamage)。属性・攻撃タイプは問わない
[CreateAssetMenu(fileName = "DamageThresholdReleaseCondition", menuName = "Scriptable Objects/Gimmick/DamageThresholdReleaseCondition")]
public class DamageThresholdReleaseCondition : HpStopperReleaseCondition
{
    [SerializeField] int _damage = 1; // 1回の攻撃の合計ダメージがこの値以上なら解除する

    public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) => attack.TotalDamage >= _damage;
}
