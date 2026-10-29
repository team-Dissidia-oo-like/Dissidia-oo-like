// アビリティ選択リストの1要素。カーソルのインデックスと紐付けるための単純なデータ保持クラス。
public class AbilitySelectElement
{
    public AbilitySelectElement(AbilityDataAsset ability, int index, bool isUsable = true, string enhancedName = null, AbilityDataAsset resolvedAbility = null, int? remainingUses = null)
    {
        Ability = ability;
        Index = index;
        IsUsable = isUsable;
        EnhancedName = enhancedName;
        ResolvedAbility = resolvedAbility ?? ability;
        RemainingUses = remainingUses;
    }

    public AbilityDataAsset Ability { get; }
    // 一覧を出した時点で実際に使うアビリティ(BuffVariantAbilityDataAssetならすり替わり先)。すり替わらなければAbilityと同じ
    public AbilityDataAsset ResolvedAbility { get; }
    public int Index { get; }
    // 一覧を出した時点で使用者がこのアビリティを使えるか。falseならグレーで表示し、確定できない
    public bool IsUsable { get; }
    // 一覧を出した時点で内容が変化しているときの表示名(例: 疾風斬り+)。変化していなければnull
    public string EnhancedName { get; }
    // 一覧を出した時点の、実際に使うアビリティ(ResolvedAbility)の残り使用回数。無制限ならnull
    public int? RemainingUses { get; }
    // 実際に使うアビリティの最大回数。0は無制限
    public int MaxUses => ResolvedAbility.MaxUses;
    // 内容が変化しているか。trueならパネルを裏返して変化用のパネルで表示する
    public bool IsEnhanced => !string.IsNullOrEmpty(EnhancedName);
}
