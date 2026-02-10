using System.Collections.Generic;
using UnityEngine;

// 右クリックメニューから作成できるようにする
[CreateAssetMenu(fileName = "NewAbility", menuName = "GameData/Ability")]
public class Ability : ScriptableObject
{
    [SerializeField] string abilityName;
    [SerializeField] int ammo;//使用可能回数
    enum Range//攻撃範囲の選択肢を定義
        {
            Single,//単体攻撃
            Whole,//全体攻撃
            Auxil//補助
        }
    [SerializeField] Range range;//攻撃範囲
    [SerializeField] List<AttackType> attackType = new List<AttackType>(1);//物理属性
    [SerializeField] List<Element> element = new List<Element>(1);//属性
    [SerializeReference]
    public AbilityDitail ditail;
}