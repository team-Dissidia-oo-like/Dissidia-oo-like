using UnityEngine;

// 反撃の構え: 受けるダメージの軽減(DamageReductionBuffDataAsset)に加えて、付いている間に攻撃を受けると、
// 指定した反撃のアビリティで攻撃者へ反撃する(D-233)。反撃の構えは軽減0.05・解除しない・持続5ターン
[CreateAssetMenu(fileName = "CounterStanceBuffData", menuName = "Scriptable Objects/StatusEffect/CounterStanceBuffDataAsset")]
public class CounterStanceBuffDataAsset : DamageReductionBuffDataAsset
{
    public AbilityDataAsset Counter; // 攻撃を受けたときに撃つ反撃のアビリティ。未設定(null)なら反撃しない

    public override AbilityDataAsset CounterAbility => Counter;
}
