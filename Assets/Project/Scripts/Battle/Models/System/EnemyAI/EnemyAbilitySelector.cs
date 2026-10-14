using System.Collections.Generic;
using System.Linq;

// 敵の手番に使うアビリティと対象を決める。
// 1. 使えない(IsUsable=false)アビリティを外す
// 2. 発動条件がすべて成立した条件付きアビリティがあれば、その中から等確率で選ぶ
// 3. 無ければ、発動条件の無いアビリティから等確率で選ぶ(成立していない条件付きは候補に入れない)
// 4. どれも無ければnull(何もしない)
// 単体対象のアビリティなら、対象も生存者から等確率で選ぶ
public class EnemyAbilitySelector
{
    public EnemyAbilitySelector(IRandomSource random)
    {
        _random = random;
    }

    readonly IRandomSource _random;

    public EnemyAction Select(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, IAbilityContext context)
    {
        var aliveOpponents = characters.Where(c => c.Team != actor.Team && c.IsAlive).ToList();
        var usable = actor.Abilities.Where(a => a.IsUsable(context)).ToList();

        var satisfied = usable
            .Where(a => HasActivationConditions(a)
                && a.ActivationConditions.All(c => c.IsSatisfied(new AbilityActivationContext(actor, a, aliveOpponents, context))))
            .ToList();
        var candidates = satisfied.Count > 0
            ? satisfied
            : usable.Where(a => !HasActivationConditions(a)).ToList();
        if (candidates.Count == 0) return null;

        var ability = PickOne(candidates);
        return new EnemyAction(ability, SelectTarget(ability.Target, actor, characters, aliveOpponents));
    }

    // ActivationConditionsが未設定(null)・空のアビリティは条件なしとして扱う
    static bool HasActivationConditions(AbilityDataAsset ability) =>
        ability.ActivationConditions != null && ability.ActivationConditions.Length > 0;

    CharacterStatus SelectTarget(AbilityTarget target, CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, List<CharacterStatus> aliveOpponents)
    {
        switch (target)
        {
            case AbilityTarget.Single:
                return aliveOpponents.Count == 0 ? null : PickOne(aliveOpponents);
            case AbilityTarget.SingleAlly:
                // 自分自身も味方として候補に入れる
                var aliveAllies = characters.Where(c => c.Team == actor.Team && c.IsAlive).ToList();
                return aliveAllies.Count == 0 ? null : PickOne(aliveAllies);
            default:
                // 全体対象(All/AllAlly)は対象を選ばない
                return null;
        }
    }

    T PickOne<T>(IReadOnlyList<T> candidates) => candidates[_random.Next(candidates.Count)];
}
