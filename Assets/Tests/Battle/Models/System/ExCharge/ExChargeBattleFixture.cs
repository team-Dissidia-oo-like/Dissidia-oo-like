using UnityEngine;

// EXチャージの使用可否・メニュー・AbilityContextのテストが共有する、実際の戦闘と同じ前提の戦闘一式。
// AbilityUseTestFixture(味方2人・敵2体。全員最大HP100で生存)と、その AbilityMotionState を購読する ExChargeManager を組み合わせる。
// Context は本番の BattleLoop と同じく、戦闘ごとに1つの AbilityUseManager と ExChargeManager を渡して組み立てる。
//
// 仮定した点(ExChargeTestFixture の冒頭コメントに加えて):
// - AbilityContext のコンストラクタは ExChargeManager を exChargeManager という名前の省略可能な引数で受け取る
//   (AbilityUseManager の abilityUseManager と同じ形)
// - IAbilityContext.GetSelfCharge(AbilityDataAsset ability) は使用者のチャージ残量を返す(int?。チャージの要らないアビリティはnull)
public class ExChargeBattleFixture
{
    public readonly AbilityUseTestFixture Battle;
    public readonly ExChargeTestFixture Ex;

    public CharacterStatus User => Battle.User;
    public CharacterStatus Ally => Battle.Ally;
    public ExChargeManager Manager => Ex.Manager;

    public ExChargeBattleFixture()
    {
        Battle = new AbilityUseTestFixture();
        Ex = new ExChargeTestFixture(Battle.AbilityMotionState);
    }

    public void Dispose()
    {
        Ex.Dispose();
        Battle.Dispose();
    }

    // チャージの必要量を指定したアビリティ(Battle側の作り方に必要量を足したもの)
    public AbilityDataAsset CreateAbility(string name, int chargeRequired = 0, int maxUses = 0, AbilityTarget target = AbilityTarget.Single)
    {
        var ability = Battle.CreateAbility(name, maxUses: maxUses, target: target);
        ability.ChargeRequired = chargeRequired;
        return ability;
    }

    // すり替わるEX(憑依斬)。元のアビリティだけが必要量を持ち、すり替わり先は0(D-263)
    public BuffVariantAbilityDataAsset CreateVariantAbility(string name, int chargeRequired, BuffDataAsset requiredBuff, AbilityDataAsset variant)
    {
        var ability = ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
        ability.Name = name;
        ability.ChargeRequired = chargeRequired;
        ability.Target = AbilityTarget.Single;
        ability.Variants.Add(new BuffVariantAbilityDataAsset.Variant { RequiredBuff = requiredBuff, Ability = variant });
        Battle.Created.Add(ability);
        return ability;
    }

    public AbilityContext Context(CharacterStatus user = null) =>
        new AbilityContext(
            user ?? User, Battle.Characters, Battle.StatusEffectManager, Battle.SpecialParameterManager,
            abilityUseManager: Battle.UseManager,
            exChargeManager: Manager);

    public bool IsUsable(AbilityDataAsset ability, CharacterStatus user = null) => ability.IsUsable(Context(user));

    public int? Charge(AbilityDataAsset ability, CharacterStatus user = null) => Manager.GetCharge((user ?? User).Id, ability);

    // userにチャージ用の行動をtimes回させる(EX以外のアビリティを使った通知。1回+20)
    public void Act(CharacterStatus user, int times)
    {
        var filler = CreateAbility("行動用", chargeRequired: 0);
        Ex.UseTimes(user, filler, times);
    }

    // userのEXを満タン(50+20×3で100)にする
    public void Fill(CharacterStatus user = null)
    {
        Act(user ?? User, 3);
    }
}
