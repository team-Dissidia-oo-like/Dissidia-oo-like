using System;
using System.Collections.Generic;
using UnityEngine;

// 右クリックメニューから作成できるようにする
[CreateAssetMenu(fileName = "NewAbility", menuName = "GameData/Ability")]
public class AbilityStatus : ScriptableObject
{
    [SerializeField] string abilityName;
        public string GetName() => abilityName;
    [SerializeField] int ammo;//使用可能回数
        public int GetAmmo() => ammo;
    [SerializeField] float magnification = 1f;
        public float GetMag() => magnification;
    [SerializeField] int attackNum = 1;
        public int GetAttackNum() => attackNum;
    public enum Range//攻撃範囲の選択肢を定義
        {
            Single,//単体攻撃
            Whole,//全体攻撃
            Auxil//補助
        }
    [SerializeField] Range range;//攻撃範囲
        public Range GetRange() => range;
    [SerializeField] List<AttackType> attackType = new List<AttackType>(1);//物理属性
        public List<AttackType> GetAttackType() => attackType;
    [SerializeField] List<Element> element = new List<Element>(1);//属性
        public List<Element> GetElement() => element;
}