using System;
using UnityEngine;

// 付与中、対象の素早さを固定値だけ上げ、対象の手番の最初に付与者のAttackに応じて回復するバフ(風の恵み)。
// 手番の最初の回復を発動させるのはBattleLoopで、要求を作るのはTurnStartHealExecutor。
// このアセットは回復量の計算と素早さの加減算だけを持つ
[CreateAssetMenu(fileName = "TurnStartHealBuffData", menuName = "Scriptable Objects/StatusEffect/TurnStartHealBuffDataAsset")]
public class TurnStartHealBuffDataAsset : BuffDataAsset
{
    public float HealAttackMultiplier = 0.5f; // 回復量 = 付与者のAttack × この倍率
    public float SpeedUpAmount = 10f;         // 付与中に上げる素早さ

    public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Speed += SpeedUpAmount;
    }

    public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
    {
        if (target == null) return;
        target.Speed -= SpeedUpAmount;
    }

    // 1回の回復量。付与者のAttack × HealAttackMultiplierを偶数丸め(Math.Roundの既定)で整数にする。アビリティのダメージ・回復量(切り捨て)とは丸め方が違う。負にはならない。付与者がいなければ0
    public int CalculateHealAmount(CharacterStatus source)
    {
        if (source == null) return 0;
        return (int)Math.Round(Math.Max(0f, source.Attack * HealAttackMultiplier));
    }
}
