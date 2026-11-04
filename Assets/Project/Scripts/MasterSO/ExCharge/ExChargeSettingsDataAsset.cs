using UnityEngine;

// EXチャージの溜まり方の数値。全キャラ共通で、戦闘ではBattleLifetimeScopeに設定した1つのアセットを使う。
// どのアビリティにチャージが要るか・必要量はAbilityDataAsset.ChargeRequiredが持つ(D-260)
[CreateAssetMenu(fileName = "ExChargeSettings", menuName = "Scriptable Objects/ExCharge/ExChargeSettingsDataAsset")]
public class ExChargeSettingsDataAsset : ScriptableObject
{
    // 自分の手番でEX以外のアビリティを1回使うたびに足す量
    [Min(0)] public int ActionCharge = 20;

    // 被ダメージで、1つの技で受けた合計ダメージが最大HPの1%につき足す量。足す量の端数は切り捨てる
    [Min(0)] public float DamageChargePerHpPercent = 1f;

    // 被ダメージで1回(1つの技)に足す量の上限
    [Min(0)] public int MaxDamageCharge = 30;

    // 被ダメージで溜まる下限。1つの技の合計ダメージが最大HPのこの%に満たなければ溜まらない(ちょうどなら溜まる)
    [Min(0)] public float MinDamageHpPercent = 5f;

    // 戦闘開始時の残量。必要量に対する割合(0〜1)。端数は切り捨てる
    [Range(0f, 1f)] public float InitialChargeRatio = 0.5f;
}
