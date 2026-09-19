using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "EnemyData", menuName = "Scriptable Objects/EnemyDataAsset")]
public class EnemyDataAsset : CharacterDataAsset
{
    public string _informationText;
    public List<AbilityDataAsset> Abilities = new();

    // 敵ギミック「HPストッパー」の設定。ReleaseConditionが未設定ならこの敵にストッパーは無いものとして扱われる
    public HpStopperSetting HpStopper = new();
}
