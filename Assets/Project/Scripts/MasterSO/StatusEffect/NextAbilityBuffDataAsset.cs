using UnityEngine;

// 大地の魔力のように、付いている間に使う次の1回のアビリティを強めるバフ。使うとその場で解除される。
// このアセット自体は値を持つだけで、読んで働かせるのはAbilityExecutor(D-208・D-209)。付与・解除のフックは使わない
[CreateAssetMenu(fileName = "NextAbilityBuffData", menuName = "Scriptable Objects/StatusEffect/NextAbilityBuffDataAsset")]
public class NextAbilityBuffDataAsset : BuffDataAsset
{
    // 次の1回の1発ごとのダメージに掛ける倍率(守備・耐性を掛けた後)。回復量には掛からない
    public float DamageMultiplier = 1f;

    // trueなら、次の1回はアビリティの使用回数を減らさない
    public bool SkipUseCost;
}
