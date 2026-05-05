using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class GaleSlash : Ability
{
    //Attack(myParameter.attack , ability.GetMag() , enemyParameter.defense));
    public override async Task select()
    {
        await StushMenu(gameObject);
        SetUp();
        Charactor.Parameter myParameter = me.GetParameter();
        Charactor.Parameter enemyParameter = targetEnemy.GetParameter();//全体攻撃の場合はList<charactor.parameter>で受け取る

        await Delegates.Instance.BeforeAct?.Invoke();
        await Anim_Attack();
        await Delegates.Instance.AfterAct?.Invoke();
    }
    private async Awaitable Anim_Attack()
    {
        
    }
}
