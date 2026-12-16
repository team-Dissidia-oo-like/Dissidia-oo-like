using UnityEngine;

// 威力を、使用者自身の最大HPとボルテージの段階から決める(例: EX-グラビティ)。使用者自身はダメージを受けない(名前の「SelfDamage」は自傷の意味ではない)
[CreateAssetMenu(fileName = "VoltageScaledSelfDamageAbilityData", menuName = "Scriptable Objects/Ability/VoltageScaledSelfDamageAbilityDataAsset")]
public class VoltageScaledSelfDamageAbilityDataAsset : AbilityDataAsset
{
    public SpecialParameterDataAsset Voltage;

    // Notion側で係数(n)が未確定のため暫定値。ゲームバランス調整で変更予定
    public float Multiplier = 1.5f;

    public override float CalculatePower(IAbilityContext context)
    {
        int voltage = context.GetSelfSpecialParameterValue(Voltage);
        int selfMaxHp = context.GetSelfMaxHp(); // 現在HPが減っていても威力は変わらない
        return selfMaxHp * (voltage * 10 * Multiplier) / 100f;
    }
}
