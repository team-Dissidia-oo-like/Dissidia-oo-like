using UnityEngine;

// 指定した属性・攻撃タイプの攻撃を受けたらHPストッパーを解除する解除条件。
// 「判定に使うかどうか」のboolを属性・攻撃タイプそれぞれに持たせることで、片方だけの指定(例: 攻撃タイプは
// 問わず火属性なら解除)も、両方指定したAND判定もできる
[CreateAssetMenu(fileName = "AttackAttributeReleaseCondition", menuName = "Scriptable Objects/Gimmick/AttackAttributeReleaseCondition")]
public class AttackAttributeReleaseCondition : HpStopperReleaseCondition
{
    [SerializeField] bool _requireAttribute; // 属性(AttributeType)を判定に使うかどうか
    [SerializeField] AttributeType _attribute; // _requireAttributeがtrueのとき、この属性の攻撃でのみ解除する
    [SerializeField] bool _requireAttackType; // 攻撃タイプ(AttackType)を判定に使うかどうか
    [SerializeField] AttackType _attackType; // _requireAttackTypeがtrueのとき、この攻撃タイプの攻撃でのみ解除する

    public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack)
    {
        // どちらも判定に使わない設定は、意図しない即時解除を避けるため「解除しない」として扱う
        if (!_requireAttribute && !_requireAttackType) return false;
        if (_requireAttribute && attack.Attribute != _attribute) return false;
        if (_requireAttackType && attack.AttackType != _attackType) return false;
        return true;
    }
}
