using UnityEngine;

// 付与中、持ち主の攻撃力・守備力・素早さを素の値に対する割合で上げる(例: 誇示・追い風)。
// 量は素の値×割合で決め、付与で足して解除で同じ量を引く。今の値に対する割合にすると、間に他の効果が付いたり外れたりしたとき
// 戻す量がずれるため(D-285)
[CreateAssetMenu(fileName = "StatRateBuffData", menuName = "Scriptable Objects/StatusEffect/StatRateBuffDataAsset")]
public class StatRateBuffDataAsset : BuffDataAsset
{
    public float AttackRate;  // 攻撃力を上げる割合(0.1=素の値の10%)。上げないなら0
    public float DefenseRate; // 守備力を上げる割合
    public float SpeedRate;   // 素早さを上げる割合

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Attack += target.BaseAttack * AttackRate;
        target.Defense += target.BaseDefense * DefenseRate;
        target.Speed += target.BaseSpeed * SpeedRate;
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Attack -= target.BaseAttack * AttackRate;
        target.Defense -= target.BaseDefense * DefenseRate;
        target.Speed -= target.BaseSpeed * SpeedRate;
    }
}
