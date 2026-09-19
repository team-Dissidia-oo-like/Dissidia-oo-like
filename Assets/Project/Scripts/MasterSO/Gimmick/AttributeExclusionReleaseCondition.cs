using System.Collections.Generic;
using UnityEngine;

// 除外リストに含まれない属性の攻撃を受けたらHPストッパーを解除する解除条件。
// 例: 水属性・無属性以外の攻撃で解除したい場合、_excludedAttributesに水属性・無属性を登録する。
// AttackAttributeReleaseCondition(一致判定)と対をなす除外判定用の派生クラス
[CreateAssetMenu(fileName = "AttributeExclusionReleaseCondition", menuName = "Scriptable Objects/Gimmick/AttributeExclusionReleaseCondition")]
public class AttributeExclusionReleaseCondition : HpStopperReleaseCondition
{
    [SerializeField] List<AttributeType> _excludedAttributes = new(); // ここに含まれる属性の攻撃では解除しない

    public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack)
    {
        // 除外リストが空(未設定)のままだと「除外対象が無い」=常にtrueになってしまい、
        // 最初に受けたどんな攻撃でも即座に解除される。設定し忘れによる意図しない即時解除を
        // 避けるため、AttackAttributeReleaseCondition側の「未設定なら解除しない」ガードに合わせる
        if (_excludedAttributes.Count == 0) return false;
        return !_excludedAttributes.Contains(attack.Attribute);
    }
}
