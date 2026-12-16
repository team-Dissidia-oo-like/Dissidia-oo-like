using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "EnemyData", menuName = "Scriptable Objects/EnemyDataAsset")]
public class EnemyDataAsset : CharacterDataAsset
{
    public string _informationText; // 編成画面の敵情報に出すフレーバーテキスト
    [TextArea] public string _hpStopperText; // 編成画面の敵情報に出すHPストッパーの説明(位置と解除条件)。HpStoppersから自動では作らず手書きする
    public List<AbilityDataAsset> Abilities = new();

    // 敵ギミック「HPストッパー」の設定。段階式(配列の先頭から順にアクティブになる)。
    // 空リスト、またはReleaseConditionが未設定の要素のみの場合はこの敵にストッパーは無いものとして扱われる
    public List<HpStopperSetting> HpStoppers = new();
}
