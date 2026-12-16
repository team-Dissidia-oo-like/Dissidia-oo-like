using UnityEngine;

// この敵(ストッパーの持ち主)にバフが1つも付いていなければ満たす解除条件。攻撃の種類は見ないので、
// 属性・攻撃タイプの解除条件と同じ段に並べて(AND)使う(例: バフの無いときの属性攻撃)
[CreateAssetMenu(fileName = "OwnerBuffAbsentReleaseCondition", menuName = "Scriptable Objects/Gimmick/OwnerBuffAbsentReleaseCondition")]
public class OwnerBuffAbsentReleaseCondition : HpStopperReleaseCondition
{
    public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) =>
        attack.OwnerBuffState == null || attack.OwnerBuffState.BuffCount == 0;
}
