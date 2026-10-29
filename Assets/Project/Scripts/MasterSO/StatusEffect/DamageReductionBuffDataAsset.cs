using UnityEngine;

// 付与中、持ち主が受けるダメージを割合で減らす(例: 気合は30%・1ヒットで解除、反撃の構えは5%・解除なし)
[CreateAssetMenu(fileName = "DamageReductionBuffData", menuName = "Scriptable Objects/StatusEffect/DamageReductionBuffDataAsset")]
public class DamageReductionBuffDataAsset : BuffDataAsset
{
    public float Rate = 0.3f;           // 軽減する割合(0.3=30%軽減)。0〜1に丸めて使う
    public bool ConsumedByHit = true;   // trueなら、持ち主が受ける最初の1ヒットだけ軽減し、そのヒットで解除する

    public override float DamageTakenMultiplier => 1f - Mathf.Clamp01(Rate);

    public override bool IsConsumedByHit => ConsumedByHit;
}
