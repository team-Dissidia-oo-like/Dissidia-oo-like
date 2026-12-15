using System;
using System.Collections.Generic;
using System.Linq;

public interface IAbilityContext
{
    ICharacterBuffState Self { get; }
    IReadOnlyList<ICharacterBuffState> Allies { get; }
    IReadOnlyList<ICharacterBuffState> Enemies { get; }
    int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter);
    int GetSelfCurrentHp();
    // 使用者の最大HP(EX-グラビティの威力に使う)。既定は0(最大HPを扱わない文脈)
    int GetSelfMaxHp() => 0;
    // 使用者の、このアビリティの残り使用回数。無制限(または数えていない)ならnull
    int? GetSelfRemainingUses(AbilityDataAsset ability);
    // 使用者の、このアビリティ(EX)のチャージ残量。チャージ無し(または数えていない)ならnull。既定は数えていない
    int? GetSelfCharge(AbilityDataAsset ability) => null;
    // 使用者が次に使うアビリティで使用回数を消費しないか(大地の魔力など)。既定は消費する
    bool WillSelfSkipUseCost() => false;

    // characterIdが今受けるダメージにかかる軽減の倍率(敵AIの予測用)。includeOneHitがfalseなら最初の1ヒットで解除される軽減を含めない。
    // ignoreReductionsがtrue(固定ダメージの技)なら、被ダメージを減らす効果を含めず、増やす効果だけを掛ける。既定は軽減なし
    float GetDamageTakenMultiplier(string characterId, bool includeOneHit, bool ignoreReductions = false) => 1f;

    // characterIdが今与えるダメージにかかる倍率(敵AIの予測用。D-244・D-245)。既定は変化なし
    float GetDamageDealtMultiplier(string characterId) => 1f;

    // characterIdの攻撃力に掛ける倍率(加速)。そのキャラの特殊パラメータの値で決まる。既定は変化なし
    float GetAttackMultiplier(string characterId) => 1f;

    // 敵AIの予測用に、abilityが付けるデバフ(TriggeredDebuffs)を付けた後のtargetと、そのtargetが受けるダメージの倍率を返す(D-269)。
    // includeOneHitはGetDamageTakenMultiplierと同じ。固定ダメージの技(ability.IsFixedDamage)なら被ダメージを減らす効果を含めない。
    // 本物の状態は変えない。既定はデバフを付けない(今の状態のまま)
    PredictedTarget PredictTarget(AbilityDataAsset ability, CharacterStatus target, bool includeOneHit) =>
        new(target, GetDamageTakenMultiplier(target.Id, includeOneHit, ability.IsFixedDamage));
}

// 敵AIの予測で使う、技のデバフを付けた後の対象(PredictTarget)
public readonly struct PredictedTarget
{
    public PredictedTarget(CharacterStatus target, float damageTakenMultiplier)
    {
        Target = target;
        DamageTakenMultiplier = damageTakenMultiplier;
    }

    // デバフを付けた後の対象。デバフを付けたときは本物の写し(守備力・耐性が変わっている)
    public CharacterStatus Target { get; }
    // Targetが受けるダメージにかかる軽減・増加の倍率
    public float DamageTakenMultiplier { get; }
}

public interface ICharacterBuffState
{
    bool HasBuff(string buffId);
    bool HasDebuff(string debuffId);
    int BuffCount { get; }
    int DebuffCount { get; }
    int CountBuffsByCategory(BuffCategory category);
    int CountDebuffsByCategory(DebuffCategory category);
}

// StatusEffectManager/SpecialParameterManager/AbilityUseManager/ExChargeManagerが保持する状態から、アビリティ計算用のIAbilityContextを組み立てる
public class AbilityContext : IAbilityContext
{
    public AbilityContext(
        CharacterStatus self,
        IReadOnlyList<CharacterStatus> characters,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager,
        // 省略(null)なら残り回数を数えていない扱い(GetSelfRemainingUsesは常にnull)
        AbilityUseManager abilityUseManager = null,
        // 省略(null)ならチャージを数えていない扱い(GetSelfChargeは常にnull)
        ExChargeManager exChargeManager = null)
    {
        _exChargeManager = exChargeManager;
        _self = self;
        _specialParameterManager = specialParameterManager;
        _abilityUseManager = abilityUseManager;
        _statusEffectManager = statusEffectManager;
        Self = statusEffectManager.GetBuffState(self.Id);
        Allies = characters
            .Where(c => c.Team == self.Team && c.Id != self.Id)
            .Select(c => statusEffectManager.GetBuffState(c.Id))
            .ToList();
        Enemies = characters
            .Where(c => c.Team != self.Team)
            .Select(c => statusEffectManager.GetBuffState(c.Id))
            .ToList();
    }

    readonly CharacterStatus _self;
    readonly SpecialParameterManager _specialParameterManager;
    readonly AbilityUseManager _abilityUseManager;
    readonly ExChargeManager _exChargeManager;
    readonly StatusEffectManager _statusEffectManager;

    public ICharacterBuffState Self { get; }
    public IReadOnlyList<ICharacterBuffState> Allies { get; }
    public IReadOnlyList<ICharacterBuffState> Enemies { get; }

    public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
        _specialParameterManager.GetValue(_self.Id, parameter);

    public int GetSelfCurrentHp() => _self.CurrentHp.CurrentValue;
    public int GetSelfMaxHp() => _self.MaxHp;

    public int? GetSelfRemainingUses(AbilityDataAsset ability) => _abilityUseManager?.GetRemaining(_self.Id, ability);
    public int? GetSelfCharge(AbilityDataAsset ability) => _exChargeManager?.GetCharge(_self.Id, ability);
    // AbilityExecutorと同じく、最初に付いている次アビリティバフだけを見る
    public bool WillSelfSkipUseCost() =>
        _statusEffectManager.GetActiveEffects(_self.Id).FirstOrDefault(e => e.Asset is NextAbilityBuffDataAsset)?.Asset is NextAbilityBuffDataAsset { SkipUseCost: true };
    public float GetDamageTakenMultiplier(string characterId, bool includeOneHit, bool ignoreReductions = false) =>
        _statusEffectManager.GetDamageTakenMultiplier(characterId, includeOneHit, ignoreReductions);
    public float GetDamageDealtMultiplier(string characterId) =>
        _statusEffectManager.GetDamageDealtMultiplier(characterId);
    public float GetAttackMultiplier(string characterId) =>
        _statusEffectManager.GetAttackMultiplier(characterId, parameter => _specialParameterManager.GetValue(characterId, parameter));

    // 対象の写しと効果一覧の写しを作り、写しへ本物のTryApplyでデバフを付けてから、写しの状態を返す(D-269)。
    // RandomOpponentの技はデバフを計算の後に付け、その技自身のヒットには効かないので、付けない(D-267)
    public PredictedTarget PredictTarget(AbilityDataAsset ability, CharacterStatus target, bool includeOneHit)
    {
        var copy = target.CreatePreviewCopy();
        var preview = _statusEffectManager.CreatePreview(copy);
        if (ability.Target != AbilityTarget.RandomOpponent)
        {
            foreach (var debuff in ability.TriggeredDebuffs ?? Array.Empty<DebuffDataAsset>())
            {
                preview.TryApply(copy.Id, debuff, _self);
            }
        }
        return new PredictedTarget(copy, preview.GetDamageTakenMultiplier(copy.Id, includeOneHit, ability.IsFixedDamage));
    }
}
