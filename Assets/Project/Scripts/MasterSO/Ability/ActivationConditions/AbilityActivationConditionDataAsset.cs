using UnityEngine;

// 敵AIがアビリティを使いやすくするための発動条件の土台(D-012: 個別ロジックは派生クラスで表す)。
// AbilityDataAsset.ActivationConditionsに設定し、すべて成立している間だけ、そのアビリティがActivationProbabilityの確率で選ばれる(D-154)。
// 使用可否(IsUsable/RequiredBuffs)とは別物で、プレイヤーのメニューには影響しない
public abstract class AbilityActivationConditionDataAsset : ScriptableObject
{
    public abstract bool IsSatisfied(AbilityActivationContext context);
}
