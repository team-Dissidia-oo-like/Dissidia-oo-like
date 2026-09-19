// HPストッパーの解除条件に渡す「受けた攻撃の情報」。AttributeType/AttackTypeだけを持つ。
// AbilityDataAssetそのものを渡さず、解除条件が参照してよい情報をこの2つに絞ることで、
// 威力・攻撃回数・対象種別といった無関係な情報へ手が届かないようにしている
public readonly struct HpStopperAttackInfo
{
    public readonly AttributeType Attribute;
    public readonly AttackType AttackType;

    public HpStopperAttackInfo(AttributeType attribute, AttackType attackType)
    {
        Attribute = attribute;
        AttackType = attackType;
    }
}
