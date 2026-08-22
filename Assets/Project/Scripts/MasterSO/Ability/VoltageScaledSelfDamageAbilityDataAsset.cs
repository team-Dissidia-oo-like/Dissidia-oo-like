using UnityEngine;

// 自身のHPに、ボルテージの段階に比例した割合ダメージを与える(例: EX-グラビティ)
[CreateAssetMenu(fileName = "VoltageScaledSelfDamageAbilityData", menuName = "Scriptable Objects/Ability/VoltageScaledSelfDamageAbilityDataAsset")]
public class VoltageScaledSelfDamageAbilityDataAsset : AbilityDataAsset
{
    public SpecialParameterDataAsset Voltage;

    // Notion側で係数(n)が未確定のため暫定値。ゲームバランス調整で変更予定
    public float Multiplier = 1.5f;

    public override float CalculatePower(IAbilityContext context)
    {
        int voltage = context.GetSelfSpecialParameterValue(Voltage);
        int selfHp = context.GetSelfCurrentHp();
        return selfHp * (voltage * 10 * Multiplier) / 100f;
    }
}
