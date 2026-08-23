// アビリティ選択リストの1要素。カーソルのインデックスと紐付けるための単純なデータ保持クラス。
public class AbilitySelectElement
{
    public AbilitySelectElement(AbilityDataAsset ability, int index)
    {
        Ability = ability;
        Index = index;
    }

    public AbilityDataAsset Ability { get; }
    public int Index { get; }
}
