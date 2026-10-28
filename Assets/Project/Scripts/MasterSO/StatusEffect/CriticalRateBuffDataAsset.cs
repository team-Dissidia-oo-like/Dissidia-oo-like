using UnityEngine;

// 付与中、持ち主(使用者)のクリティカル率を加算で上げるバフ(天性の銃使いなど)。
// 率を集める入口は StatusEffectManager.GetCriticalRate(D-215)
[CreateAssetMenu(fileName = "CriticalRateBuffData", menuName = "Scriptable Objects/StatusEffect/CriticalRateBuffDataAsset")]
public class CriticalRateBuffDataAsset : BuffDataAsset
{
    public float Rate = 0.4f;                      // 加算するクリティカル率(0.4=+40%)
    public bool OnlyWhenTargetHasNoBuffs = false;  // trueなら、攻撃する相手にバフが1つも付いていないときだけ効く(天性の銃使い)
}
