using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using R3;

// StatusEffectManager.EffectsChangedをキャラIDで絞り込み、そのキャラの効果一覧を表示用の値(StatusEffectIconData)へ写して流す。
// GetActiveEffectsが返すのは生きたリストで要素も可変なため、通知のたびに値を写した一覧を作り直して渡す。
public class StatusEffectDisplay_ViewModel
{
    public StatusEffectDisplay_ViewModel(StatusEffectManager statusEffectManager)
    {
        _statusEffectManager = statusEffectManager;
    }

    readonly StatusEffectManager _statusEffectManager;

    // 指定キャラのアイコン一覧を流す。購読した時点で現在の一覧を1回流し、以降はそのキャラの一覧が変わるたびに流す。
    // 並びは付与順(AppliedOrder昇順、右端が最新)。GetActiveEffectsの並びは押し出し・上書きで付与順からずれるため並べ直す
    public Observable<IReadOnlyList<StatusEffectIconData>> ObserveEffects(string characterId) =>
        _statusEffectManager.EffectsChanged
            .Where(id => id == characterId)
            .Prepend(characterId)
            .Select(_ => CreateIconDataList(characterId));

    IReadOnlyList<StatusEffectIconData> CreateIconDataList(string characterId) =>
        _statusEffectManager.GetActiveEffects(characterId)
            .OrderBy(e => e.AppliedOrder)
            .Select(ToIconData)
            .ToList();

    static StatusEffectIconData ToIconData(ActiveStatusEffect effect) => new(
        effect.Asset.Icon,
        ResolvePlaceholderLetter(effect.Name),
        effect.Asset is BuffDataAsset,
        effect.Frame,
        effect.RemainingTurns,
        effect.AppliedOrder);

    // 効果名の1文字目(サロゲートペア等で2文字以上になる文字も1文字として扱う)。効果名が空なら空文字
    static string ResolvePlaceholderLetter(string name) =>
        string.IsNullOrEmpty(name) ? string.Empty : StringInfo.GetNextTextElement(name);
}
