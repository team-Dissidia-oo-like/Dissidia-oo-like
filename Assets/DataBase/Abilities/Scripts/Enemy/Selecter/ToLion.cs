using UnityEngine;

public class ToLion : EnemyAbilitySelecter
{
    public override async Awaitable Select(int myId)
    {
        await GetContext();
        //ギミック用の即死技等がある場合は、ここでそのアビリティをリストから除外する ( 消してはいけない　消してはいけない　消してはいけない )
        AbilityStatus chosedAbility = RandomChoice_Ability(myAbilityStatuses);

        DamageProcessor.Instance.DoEnemyAbility(chosedAbility, myId);
        gameObject.GetComponent<CharactorInstance>().StartAnimation(chosedAbility);
    }

}
