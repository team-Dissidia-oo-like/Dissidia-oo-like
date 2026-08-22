using UnityEngine;

// 付与中、対象の防御力を固定値だけ下げる(例: 守備力ダウン)
[CreateAssetMenu(fileName = "DefenseDownDebuffData", menuName = "Scriptable Objects/StatusEffect/DefenseDownDebuffDataAsset")]
public class DefenseDownDebuffDataAsset : DebuffDataAsset
{
    public float Amount = 5f;

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Defense -= Amount;
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Defense += Amount;
    }
}
