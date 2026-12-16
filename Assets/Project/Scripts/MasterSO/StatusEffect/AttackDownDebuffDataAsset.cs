using UnityEngine;

// 付与中、対象の攻撃力を固定値だけ下げる(例: 攻撃力ダウン)
[CreateAssetMenu(fileName = "AttackDownDebuffData", menuName = "Scriptable Objects/StatusEffect/AttackDownDebuffDataAsset")]
public class AttackDownDebuffDataAsset : DebuffDataAsset
{
    public float Amount = 5f;

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Attack -= Amount;
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Attack += Amount;
    }
}
