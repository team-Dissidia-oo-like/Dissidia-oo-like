using System;
using UnityEngine;

// 付与中、持ち主の攻撃力をボルテージの段階に応じて上げ、持ち主の手番の終わりに次の行動順を1つ上げる(例: 加速)
[CreateAssetMenu(fileName = "AccelerationBuffData", menuName = "Scriptable Objects/StatusEffect/AccelerationBuffDataAsset")]
public class AccelerationBuffDataAsset : BuffDataAsset
{
    // 攻撃力の上昇に使う特殊パラメータ(ボルテージ)。未設定なら攻撃力は変えない
    public SpecialParameterDataAsset Voltage;
    // ボルテージ1あたりの攻撃力の上昇率(0.03=3%)
    public float AttackRatePerVoltage = 0.03f;

    // ボルテージはダメージを計算するその時点の値を読む(付与中に段階が上がれば攻撃力も上がる)
    public override float GetAttackMultiplier(Func<SpecialParameterDataAsset, int> getSpecialParameterValue)
    {
        if (Voltage == null || getSpecialParameterValue == null) return 1f;
        return 1f + AttackRatePerVoltage * getSpecialParameterValue(Voltage);
    }

    public override bool HastensOnOwnTurnEnd => true;
}
