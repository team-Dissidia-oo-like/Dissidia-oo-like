using System.Collections.Generic;
using System.Linq;

// 敵の手番に使うアビリティと対象を決める。
// 1. 使えない(IsUsable=false)アビリティを外す
// 2. 残りを「発動条件がすべて成立した条件付き(成立組)」と「発動条件の無いもの(条件なし組)」に分ける。
//    成立していない条件付きはどちらにも入れない(候補外)
// 3. 成立組の各アビリティは自分のActivationProbabilityの確率で選ばれ、外れたら条件なし組から等確率で選ぶ。
//    確率の合計が1を超えたら比率を保って合計1に縮める。条件なし組が空なら成立組から確率の比率どおりに選ぶ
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
        var unconditional = usable.Where(a => !HasActivationConditions(a)).ToList();

        var ability = SelectAbility(satisfied, unconditional);
        if (ability == null) return null;
        return new EnemyAction(ability, SelectTarget(ability.Target, actor, characters, aliveOpponents));
    }

    // 成立組を確率で、外れたら条件なし組を等確率で選ぶ。どちらも空ならnull
    AbilityDataAsset SelectAbility(List<AbilityDataAsset> satisfied, List<AbilityDataAsset> unconditional)
    {
        if (satisfied.Count == 0) return unconditional.Count == 0 ? null : PickOne(unconditional);

        var total = satisfied.Sum(a => a.ActivationProbability);
        if (unconditional.Count == 0)
        {
            // 必ず成立組のどれかを使う。比率の合計が0なら比べようがないので等確率
            if (total <= 0f) return PickOne(satisfied);
            return PickByCumulative(satisfied, _random.NextDouble(), 1.0 / total) ?? satisfied[^1];
        }

        // 合計が1以下ならそのままの確率、超えたら合計1に縮める。当たらなければ条件なし組へ
        var scale = total > 1f ? 1.0 / total : 1.0;
        return PickByCumulative(satisfied, _random.NextDouble(), scale) ?? PickOne(unconditional);
    }

    // 並び順に確率(×scale)を累積し、引いた値が累積値を下回った最初のアビリティを返す。どれにも当たらなければnull
    static AbilityDataAsset PickByCumulative(List<AbilityDataAsset> abilities, double roll, double scale)
    {
        var cumulative = 0.0;
        foreach (var ability in abilities)
        {
            cumulative += ability.ActivationProbability * scale;
            if (roll < cumulative) return ability;
        }
        return null;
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
