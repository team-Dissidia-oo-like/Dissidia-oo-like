using UnityEngine;

// 付与中、対象の素早さを固定値だけ下げる(例: 素早さダウン)
[CreateAssetMenu(fileName = "SpeedDownDebuffData", menuName = "Scriptable Objects/StatusEffect/SpeedDownDebuffDataAsset")]
public class SpeedDownDebuffDataAsset : DebuffDataAsset
{
    public float Amount = 5f;

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Speed -= Amount;
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Speed += Amount;
    }
}
