using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public class GaleSlash : Ability
{
    //Attack(myParameter.attack , ability.GetMag() , enemyParameter.defense));
    Charactor.Parameter myParameter;
    Charactor.Parameter enemyParameter;
    public override async Task select()
    {
        await StushMenu(gameObject);
        SetUp();
        myParameter = me.GetParameter();
        enemyParameter = targetEnemyCha.GetParameter();//全体攻撃の場合はList<charactor.parameter>で受け取る

        //await BattleMaster.Instance.BeforeAct?.Invoke();
        await Anim_Attack();
        await BattleMaster.Instance.AfterAct?.Invoke();
    }
    private async Awaitable Anim_Attack()
    {
        List<int> totalDamage = new List<int>();
        for(int i = 0; i < 3; i++)
        {
            int damage = Attack(myParameter.attack , ability.GetMag() , enemyParameter.defense);
            StartCoroutine(targetInstanceC.WriteDamage(damage));
            totalDamage.Add(damage);
            await Awaitable.WaitForSecondsAsync(0.4f);
        }
        await Awaitable.WaitForSecondsAsync(0.7f);
        StartCoroutine(targetInstanceC.WriteTotalDmage(totalDamage.Sum()));
        
    }
}
