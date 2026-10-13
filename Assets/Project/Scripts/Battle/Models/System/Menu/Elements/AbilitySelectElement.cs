// アビリティ選択リストの1要素。カーソルのインデックスと紐付けるための単純なデータ保持クラス。
public class AbilitySelectElement
{
    public AbilitySelectElement(AbilityDataAsset ability, int index, bool isUsable = true)
    {
        Ability = ability;
        Index = index;
        IsUsable = isUsable;
    }

    public AbilityDataAsset Ability { get; }
    public int Index { get; }
    // 一覧を出した時点で使用者がこのアビリティを使えるか。falseならグレーで表示し、確定できない
    public bool IsUsable { get; }
}
