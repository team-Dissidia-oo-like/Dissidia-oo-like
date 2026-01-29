using UnityEngine;

public abstract class Ability : MonoBehaviour
{

public string abilityName;
public int ammo;//使用可能回数
public string physicsElement;//物理属性
public string element;//属性
public abstract void Act();//実行処理

}
