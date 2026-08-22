using UnityEngine;

// 付与されると、指定した競合バフが対象から消える(例: 青龍の加護⇔濡烏の加護。双方に相手を設定する)
[CreateAssetMenu(fileName = "MutuallyExclusiveBuffData", menuName = "Scriptable Objects/StatusEffect/MutuallyExclusiveBuffDataAsset")]
public class MutuallyExclusiveBuffDataAsset : BuffDataAsset
{
    public BuffDataAsset ConflictingBuff;

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null || ConflictingBuff == null) return;
        statusEffectManager.TryRemoveEffect(target.Id, ConflictingBuff);
    }
}
