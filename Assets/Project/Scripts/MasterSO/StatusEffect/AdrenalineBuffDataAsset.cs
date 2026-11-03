using UnityEngine;

// 付与中、持ち主が使う技の2発目以降のダメージを、1発ごとに上げる(例: アドレナリン)
[CreateAssetMenu(fileName = "AdrenalineBuffData", menuName = "Scriptable Objects/StatusEffect/AdrenalineBuffDataAsset")]
public class AdrenalineBuffDataAsset : BuffDataAsset
{
    // 1発ごとのダメージの上昇率(0.05=5%)。1発目は上げず、2発目1.05倍、3発目1.10倍…
    public float DamageRatePerHit = 0.05f;

    public override float GetHitDamageMultiplier(int hitIndex) => 1f + DamageRatePerHit * hitIndex;
}
