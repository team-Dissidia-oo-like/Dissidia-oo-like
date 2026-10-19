using UnityEngine;

// 状態効果の大まかな分類 → アイコン画像の対応表。効果アセットごとに画像を設定しなくても、分類から画像が決まるようにする。
// 効果アセット側のIconが設定されていればそちらを優先する(個別の上書き)。どの欄も未設定ならView側の仮表示になる
[CreateAssetMenu(fileName = "StatusEffectIconTable", menuName = "Scriptable Objects/StatusEffectIconTableDataAsset")]
public class StatusEffectIconTableDataAsset : ScriptableObject
{
    public Sprite CoverBuffIcon; // バフ(Category=Cover)。かばう系
    public Sprite OtherBuffIcon; // それ以外のバフ
    public Sprite AttackDownIcon; // デバフ(Category=AttackDown)
    public Sprite DefenseDownIcon; // デバフ(Category=DefenseDown)
    public Sprite SpeedDownIcon; // デバフ(Category=SpeedDown)
    public Sprite TrapIcon; // デバフ(Category=Trap)
    public Sprite OtherDebuffIcon; // それ以外のデバフ

    public Sprite Resolve(StatusEffectDataAsset effect) => effect switch
    {
        BuffDataAsset buff => buff.Category == BuffCategory.Cover ? CoverBuffIcon : OtherBuffIcon,
        DebuffDataAsset debuff => debuff.Category switch
        {
            DebuffCategory.AttackDown => AttackDownIcon,
            DebuffCategory.DefenseDown => DefenseDownIcon,
            DebuffCategory.SpeedDown => SpeedDownIcon,
            DebuffCategory.Trap => TrapIcon,
            _ => OtherDebuffIcon,
        },
        _ => null,
    };
}
