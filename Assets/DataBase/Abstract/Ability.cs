using System;
using System.Collections.Generic;
using Mono.Cecil;
using UnityEngine;

public abstract class Ability : MonoBehaviour
{
//protected について
/*
    public private のような修飾子の一つ。
    継承先のクラスでは自由に扱えるが、それ以外のクラスではPrivateと同等の扱いを受ける。
*/

[SerializeField] protected string abilityName;
[SerializeField] protected int ammo;//使用可能回数
protected enum Range//攻撃範囲の選択肢を定義
    {
        Single,//単体攻撃
        Whole,//全体攻撃
        Auxil//補助
    }
[SerializeField] protected Range range;//攻撃範囲
[SerializeField] protected List<AttackType> attackType = new List<AttackType>(1);//物理属性
[SerializeField] protected List<Element> element = new List<Element>(1);//属性
public abstract void Act();//実行処理

}
