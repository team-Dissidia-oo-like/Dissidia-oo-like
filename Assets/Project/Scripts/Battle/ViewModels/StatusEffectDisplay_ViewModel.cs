using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using R3;
using UnityEngine;

// StatusEffectManager.EffectsChangedをキャラIDで絞り込み、そのキャラの効果一覧を表示用の値(StatusEffectIconData)へ写して流す。
// GetActiveEffectsが返すのは生きたリストで要素も可変なため、通知のたびに値を写した一覧を作り直して渡す。
public class StatusEffectDisplay_ViewModel
{
    public StatusEffectDisplay_ViewModel(StatusEffectManager statusEffectManager) : this(statusEffectManager, null)
    {
    }

    // iconTable: 分類 → 画像の対応表。nullなら効果アセットのIconだけを使う
    public StatusEffectDisplay_ViewModel(StatusEffectManager statusEffectManager, StatusEffectIconTableDataAsset iconTable)
    {
        _statusEffectManager = statusEffectManager;
        _iconTable = iconTable;
    }

    readonly StatusEffectManager _statusEffectManager;
    readonly StatusEffectIconTableDataAsset _iconTable;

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

    // 効果1件を表示用の値へ写す。バフ・デバフ確認画面(StatusInspect_ViewModel)でも頭上の列と同じ見た目にするため公開する
    public StatusEffectIconData ToIconData(ActiveStatusEffect effect) => new(
        ResolveIcon(effect.Asset),
        ResolvePlaceholderLetter(effect.Name),
        effect.Asset is BuffDataAsset,
        effect.Frame,
        effect.RemainingTurns,
        effect.AppliedOrder);

    // 効果アセットのIconが設定されていればそれを優先し(個別の上書き)、無ければ分類の対応表から引く
    Sprite ResolveIcon(StatusEffectDataAsset asset)
    {
        if (asset.Icon != null) return asset.Icon;
        return _iconTable != null ? _iconTable.Resolve(asset) : null;
    }

    // 効果名の1文字目(サロゲートペア等で2文字以上になる文字も1文字として扱う)。効果名が空なら空文字
    static string ResolvePlaceholderLetter(string name) =>
        string.IsNullOrEmpty(name) ? string.Empty : StringInfo.GetNextTextElement(name);
}
