using System.Collections.Generic;

// アビリティの残り使用回数を、戦闘ごとに(キャラID, アビリティ)の組で持つ(D-204)。
// 初めて数えるときにAbilityDataAsset.MaxUsesから始めるので、戦闘開始時の登録は無い。戦闘ごとに作られるため持ち越さない。
// MaxUsesが0(無制限)のアビリティは数えない。
// キーのキャラIDはCharacterStatus.Idなので、同じアセットのキャラが同じ戦闘に複数体いると残りを共有してしまう
// (SpecialParameterManager・StatusEffectManagerと同じ前提。今の敵は無制限なので起きない)。
// アビリティはIdではなくインスタンスで区別する(Idは設定済みのアセットにしか入っていないため)。
public class AbilityUseManager
{
    readonly Dictionary<(string, AbilityDataAsset), int> _remaining = new();

    // 残り回数を返す。無制限(MaxUsesが0以下)ならnull
    public int? GetRemaining(string characterId, AbilityDataAsset ability)
    {
        if (ability.MaxUses <= 0) return null;
        return _remaining.TryGetValue((characterId, ability), out var remaining) ? remaining : ability.MaxUses;
    }

    // 残り回数を1減らす。0で止まり、無制限のアビリティは何もしない
    public void Consume(string characterId, AbilityDataAsset ability)
    {
        var remaining = GetRemaining(characterId, ability);
        if (remaining == null) return;
        _remaining[(characterId, ability)] = System.Math.Max(0, remaining.Value - 1);
    }
}
