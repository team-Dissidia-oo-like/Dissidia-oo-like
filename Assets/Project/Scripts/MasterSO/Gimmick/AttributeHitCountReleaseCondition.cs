using UnityEngine;

// 指定した属性のヒットを、段が止まってから累計で指定回数以上受けたら解除する解除条件。
// 累計はHpStopperが持ち、この条件はHpStopperAttackInfoに載った値を見るだけ(アセットは複数の敵・段で共有されるため。D-282)
[CreateAssetMenu(fileName = "AttributeHitCountReleaseCondition", menuName = "Scriptable Objects/Gimmick/AttributeHitCountReleaseCondition")]
public class AttributeHitCountReleaseCondition : HpStopperReleaseCondition
{
    [SerializeField] AttributeType _attribute; // 数える属性
    [SerializeField] int _count = 1; // この回数以上で解除する

    public AttributeType Attribute => _attribute; // 数える属性(表示の進捗に使う)
    public int Count => _count; // 解除に必要な回数(表示の進捗に使う)

    public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) =>
        attack.Attribute == _attribute && attack.CumulativeAttributeHitCount >= _count;
}
