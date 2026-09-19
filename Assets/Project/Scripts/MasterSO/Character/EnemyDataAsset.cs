using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "EnemyData", menuName = "Scriptable Objects/EnemyDataAsset")]
public class EnemyDataAsset : CharacterDataAsset
{
    public string _informationText;
    public List<AbilityDataAsset> Abilities = new();

    // 敵ギミック「HPストッパー」の設定。段階式(配列の先頭から順にアクティブになる)。
    // 空リスト、またはReleaseConditionが未設定の要素のみの場合はこの敵にストッパーは無いものとして扱われる
    public List<HpStopperSetting> HpStoppers = new();
}
