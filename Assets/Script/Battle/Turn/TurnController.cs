using System.Collections.Generic;
using System.Linq;
using Mono.Cecil.Cil;
using UnityEngine;

public class TurnController : MonoBehaviour
{
    List<(GameObject,int)> members = new List<(GameObject,int)>();
    List<(GameObject,int)> enemies = new List<(GameObject,int)>();
    List<(Charactor,int)> TurnJudge()
    {
        members = AddIndex(Members.Instance.GetMembers());
        enemies = AddIndex(Members.Instance.GetEnemies());

        List<(GameObject,int)> allMember = new List<(GameObject,int)>();
        allMember.AddRange(members);
        allMember.AddRange(enemies);

        List<((Charactor,int),float)> charafloat = new List<((Charactor,int), float)>();
        
        for(int i=0;i<allMember.Count;i++)
        {
            Charactor c = allMember[i].Item1.GetComponent<CharactorInstance>().GetCharactor();
            float randNum = Random.Range(-1.5f , 1.5f);
            charafloat.Add(((c,allMember[i].Item2),randNum));
        }

        var sortedList = charafloat.OrderBy(x => x.Item1.Item1.GetParameter().speed * x.Item2).Reverse().ToList();

        List<(Charactor,int)> ans = new List<(Charactor, int)>();
        for(int i=0;i<sortedList.Count;i++)
        {
            var element = sortedList[i].Item1;
            ans.Add(element);
        }

        return ans;
        List<(T,int)> AddIndex<T>(List<T> values)
            {
                List<(T,int)> ans = new List<(T, int)>();
                for(int i = 0; i < values.Count; i++)
                {
                    ans.Add((values[i],i));
                }
                return ans;
            }
        
    }


    public async Awaitable Facilitator()
    {
        //ターン開始アニメーションを追加
        List<(Charactor,int)> turnList = TurnJudge();
        //ターンアイコンのアニメーションを追加

        foreach(var charactorInt in turnList)
        {
            GameObject featureObj = Members.Instance.GetMembers()[charactorInt.Item2];
            CharactorInstance charactorInstance = featureObj.GetComponent<CharactorInstance>();

            await FeatureTurn(charactorInstance);
        }
    }
    async Awaitable FeatureTurn(CharactorInstance cins)
    {
        Charactor charactor = cins.GetCharactor();
        
        await AbilityController.Instance.ChooseAbility(charactor);
    }

}
