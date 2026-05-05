using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class GaleSlash : Ability
{
    public override async Task select()
    {
        await StushMenu(gameObject);
        SetUp();
        Charactor.Parameter myParameter = me.GetParameter();
        Charactor.Parameter enemyParameter = targetEnemy.GetParameter();//全体攻撃の場合はList<charactor.parameter>で受け取る

        Delegates.Instance.BeforeAct?.Invoke();
        Debug.Log("damage = "+Attack(myParameter.attack , ability.GetMag() , enemyParameter.defense));
    }
    
}
