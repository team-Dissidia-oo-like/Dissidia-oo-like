// 対象選択リストの1要素。カーソルのインデックスと紐付けるための単純なデータ保持クラス。
public class TargetSelectElement
{
    public TargetSelectElement(CharacterStatus target, int index)
    {
        Target = target;
        Index = index;
    }

    public CharacterStatus Target { get; }
    public int Index { get; }
}
