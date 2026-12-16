// HPストッパーの解除条件に渡す「受けた攻撃の情報」。HpStopperManagerが対象(ストッパーの持ち主)ごとに組み立てる(D-281)。
// AbilityDataAssetそのものは渡さない。威力・攻撃回数ではなく、実際に受けた結果(ダメージ・ヒット数)で判定させるため。
// 状態効果は StatusEffectManager ではなく読み取り専用のビューで渡し、解除条件から付与・解除ができないようにしている
public readonly struct HpStopperAttackInfo
{
    public readonly AttributeType Attribute;
    public readonly AttackType AttackType;
    // この攻撃で持ち主が受けた、回復以外のヒットのダメージの合計(HPストッパーで止められた分も含む計算上の値)
    public readonly int TotalDamage;
    // この攻撃で持ち主が受けた、回復以外のヒットの数
    public readonly int HitCount;
    // この攻撃の分を足した後の、段が止まってから受けたAttributeと同じ属性のヒット数の累計(累計はHpStopperが持つ。D-282)
    public readonly int CumulativeAttributeHitCount;
    // 攻撃したキャラ(要求の行為者。トラップなら置いたキャラ)に付いている状態効果
    public readonly ICharacterBuffState AttackerBuffState;
    // ストッパーの持ち主に付いている状態効果
    public readonly ICharacterBuffState OwnerBuffState;

    public HpStopperAttackInfo(AttributeType attribute, AttackType attackType, int totalDamage, int hitCount,
        int cumulativeAttributeHitCount, ICharacterBuffState attackerBuffState, ICharacterBuffState ownerBuffState)
    {
        Attribute = attribute;
        AttackType = attackType;
        TotalDamage = totalDamage;
        HitCount = hitCount;
        CumulativeAttributeHitCount = cumulativeAttributeHitCount;
        AttackerBuffState = attackerBuffState;
        OwnerBuffState = ownerBuffState;
    }
}
