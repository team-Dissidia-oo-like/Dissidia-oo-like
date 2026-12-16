using UnityEngine;

// 付与中、火耐性と守備力を固定値で、素早さを素の値に対する割合で下げる(粘性オイル)。
// 守備力を固定値にしたのは、割合だと守備力の低いキャラにほとんど効かないため(ダメージは256−守備力で効く)。
// 複数のステータスを動かす効果は、それぞれ専用の派生で作る(D-200・D-246)。素早さの割合は素の値から求める(D-285)
[CreateAssetMenu(fileName = "ViscousOilDebuffData", menuName = "Scriptable Objects/StatusEffect/ViscousOilDebuffDataAsset")]
public class ViscousOilDebuffDataAsset : DebuffDataAsset
{
    public float FireResistanceAmount = 0.5f; // 火耐性を下げる量(正の値)
    public float DefenseAmount = 20f;         // 守備力を下げる固定値
    public float SpeedRate = 0.1f;            // 素早さを下げる割合(0.1=素の値の10%)

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.AddAttributeResistance(AttributeType.Fire, -FireResistanceAmount);
        target.Defense -= DefenseAmount;
        target.Speed -= target.BaseSpeed * SpeedRate;
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.AddAttributeResistance(AttributeType.Fire, FireResistanceAmount);
        target.Defense += DefenseAmount;
        target.Speed += target.BaseSpeed * SpeedRate;
    }
}
