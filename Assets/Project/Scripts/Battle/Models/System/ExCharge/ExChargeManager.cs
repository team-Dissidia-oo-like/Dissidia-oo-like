using System;
using System.Collections.Generic;
using R3;

// EXアビリティのチャージ残量を、戦闘ごとに(キャラID, アビリティ)の組で持つ(D-259)。
// 初めて読むときに必要量×開始時の割合から始めるので、戦闘開始時の登録は無い。戦闘ごとに作られるため持ち越さない。
// ChargeRequiredが0(チャージ無し)のアビリティは数えない。アビリティはIdではなくインスタンスで区別する(AbilityUseManagerと同じ)。
// 増えるのは、手番でEX以外を使ったとき(NotifyAbilityUsed。D-262)と、技を受けたとき(OnMotionFinishedの対象ごとの合計。D-261)。
// どちらも、そのキャラのAbilitiesのうちチャージを持つものすべてに足し、必要量で止める。
// すり替わるEX(憑依斬)は、一覧に並ぶ元のアビリティで数える(D-263)
public class ExChargeManager : IDisposable
{
    readonly ExChargeSettingsDataAsset _settings;
    readonly Dictionary<(string, AbilityDataAsset), int> _charges = new();
    readonly IDisposable _subscription;

    public ExChargeManager(ExChargeSettingsDataAsset settings, AbilityMotionState abilityMotionState)
    {
        _settings = settings;
        _subscription = abilityMotionState.OnMotionFinished.Subscribe(AddDamageCharges);
    }

    // 残量を返す。チャージ無し(ChargeRequiredが0以下)ならnull
    public int? GetCharge(string characterId, AbilityDataAsset ability)
    {
        if (ability.ChargeRequired <= 0) return null;
        return _charges.TryGetValue((characterId, ability), out var charge) ? charge : InitialCharge(ability);
    }

    // 手番で技を使った直後にBattleLoopが呼ぶ。abilityは選んだ(すり替わる前の)アビリティ。
    // チャージを持つアビリティなら0に戻し、それ以外なら使用者のチャージを持つアビリティすべてに行動のぶんを足す
    public void NotifyAbilityUsed(CharacterStatus actor, AbilityDataAsset ability)
    {
        if (ability.ChargeRequired > 0)
        {
            _charges[(actor.Id, ability)] = 0;
            return;
        }
        Add(actor, _settings.ActionCharge);
    }

    public void Dispose() => _subscription.Dispose();

    // 1つの技(モーション1回)で対象ごとに受けた合計ダメージから足す。回復は合計に含まれない(AbilityMotionState側)
    void AddDamageCharges(IReadOnlyList<AbilityHitTargetDamage> totalByTarget)
    {
        foreach (var total in totalByTarget)
        {
            Add(total.Target, CalculateDamageCharge(total.Damage, total.Target.MaxHp));
        }
    }

    // 下限未満(ダメージ0を含む)なら0、それ以外は最大HPに対する割合×係数を切り捨て、上限で切る
    int CalculateDamageCharge(int damage, int maxHp)
    {
        if (damage <= 0 || maxHp <= 0) return 0;
        var hpPercent = damage * 100.0 / maxHp;
        // 割り切れる値(5%ちょうどなど)が浮動小数の誤差で下限・切り捨ての境目を割らないよう、わずかに足して比べる
        if (hpPercent + 1e-9 < _settings.MinDamageHpPercent) return 0;
        var charge = (int)Math.Floor(hpPercent * _settings.DamageChargePerHpPercent + 1e-9);
        return Math.Min(charge, _settings.MaxDamageCharge);
    }

    void Add(CharacterStatus character, int amount)
    {
        if (amount <= 0) return;
        foreach (var ability in character.Abilities)
        {
            if (ability == null || ability.ChargeRequired <= 0) continue;
            var current = GetCharge(character.Id, ability).Value;
            _charges[(character.Id, ability)] = Math.Min(ability.ChargeRequired, current + amount);
        }
    }

    int InitialCharge(AbilityDataAsset ability) => (int)Math.Floor(ability.ChargeRequired * _settings.InitialChargeRatio);
}
