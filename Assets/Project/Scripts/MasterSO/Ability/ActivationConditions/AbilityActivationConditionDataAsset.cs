using UnityEngine;

// 敵AIがアビリティを優先して使うための発動条件の土台(D-012: 個別ロジックは派生クラスで表す)。
// AbilityDataAsset.ActivationConditionsに設定し、すべて成立したときだけそのアビリティを優先する(D-154)。
// 使用可否(IsUsable/RequiredBuffs)とは別物で、プレイヤーのメニューには影響しない
public abstract class AbilityActivationConditionDataAsset : ScriptableObject
{
    public abstract bool IsSatisfied(AbilityActivationContext context);
}
