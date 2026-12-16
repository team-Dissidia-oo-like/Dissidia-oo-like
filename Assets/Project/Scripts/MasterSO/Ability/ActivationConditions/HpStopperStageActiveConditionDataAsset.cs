using UnityEngine;

// 使う敵自身のHPストッパーの、指定した段が止まっている(止まった後、解除が確定する前)ときに成立する(例: 粘性オイル)。
// 解除が予約されただけの間はまだ止まっているとみなす。段はStopHpの値ではなく番号で指定する。
// HP調整で止まるHPを変えても、このアセットを直さずに済むようにするため(D-286)
[CreateAssetMenu(fileName = "HpStopperStageActiveCondition", menuName = "Scriptable Objects/Ability/ActivationCondition/HpStopperStageActiveConditionDataAsset")]
public class HpStopperStageActiveConditionDataAsset : AbilityActivationConditionDataAsset
{
    // 段の番号。EnemyDataAsset.HpStoppersの並び順で0始まり
    public int StageIndex;

    public override bool IsSatisfied(AbilityActivationContext context)
    {
        var stopper = context.Actor?.HpStopper;
        return stopper != null && stopper.StageIndex == StageIndex && stopper.IsActive;
    }
}
