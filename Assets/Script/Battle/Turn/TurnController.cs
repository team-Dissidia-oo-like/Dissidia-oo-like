using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class TurnController : MonoBehaviour
{
    public static TurnController Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    List<(GameObject,int)> members = new List<(GameObject,int)>();
    List<(GameObject,int)> enemies = new List<(GameObject,int)>();
    List<(Charactor,int)> TurnJudge()
    {
        members = AddTuple(Members.Instance.GetMembers());
        enemies = AddTuple(Members.Instance.GetEnemies());

        List<(GameObject,int)> allMember = new List<(GameObject,int)>();
        allMember.AddRange(members);
        allMember.AddRange(enemies);

        List<((Charactor,int),float)> charafloat = new List<((Charactor,int), float)>();
        
        for(int i=0;i<allMember.Count;i++)
        {
            Charactor c = allMember[i].Item1.GetComponent<CharactorInstance>().GetMyCharactor();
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
        List<(GameObject, int)> AddTuple(List<GameObject> values)
        {
            List<(GameObject, int)> ans = new List<(GameObject, int)>();
            foreach(GameObject obj in values)
            {
                ans.Add( (obj, obj.GetComponent<CharactorInstance>().GetId() ) );
            }
            return ans;
        }
        
    }

    int turn = 1;
    public async Awaitable Facilitator()
    {
        //ターン開始アニメーションを追加
        List<(Charactor,int)> turnList = TurnJudge();
        await TurnView.Instance.LineupIcon(turnList);//ターンアイコンのアニメーションを追加

        foreach(var charactorInt in turnList)
        {
            currentId = charactorInt.Item2;
            if (charactorInt.Item1.GetEnemy())
            {
                await Members.Instance.GetEnemies()[charactorInt.Item2].GetComponent<EnemyAbilitySelecter>().Select(charactorInt.Item2);
            }
            else await AbilityController.Instance.ChooseAbility(charactorInt.Item1);
            isTurnEnd = true;
            while (isTurnEnd)
            {
                await Awaitable.NextFrameAsync();
            }
            await TurnView.Instance.TurnEnd();
        }
    }
    bool isTurnEnd = true;
    public void TurnEnd() => isTurnEnd = false;
    public int currentId {get; private set;}
}
