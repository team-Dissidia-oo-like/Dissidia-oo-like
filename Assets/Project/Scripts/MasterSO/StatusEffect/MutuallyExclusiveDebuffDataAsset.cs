using UnityEngine;

// 付与されると、指定した競合デバフが対象から消える(例: 青龍の威圧⇔濡鳥の怨念。双方に相手を設定する)
[CreateAssetMenu(fileName = "MutuallyExclusiveDebuffData", menuName = "Scriptable Objects/StatusEffect/MutuallyExclusiveDebuffDataAsset")]
public class MutuallyExclusiveDebuffDataAsset : DebuffDataAsset
{
    public DebuffDataAsset ConflictingDebuff;

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null || ConflictingDebuff == null) return;
        statusEffectManager.TryRemoveEffect(target.Id, ConflictingDebuff);
    }
}
