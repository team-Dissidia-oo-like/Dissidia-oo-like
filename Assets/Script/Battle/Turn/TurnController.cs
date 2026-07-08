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
    List<(Character,int)> TurnJudge()
    {
        members = AddTuple(Members.Instance.GetMembers());
        enemies = AddTuple(Members.Instance.GetEnemies());

        List<(GameObject,int)> allMember = new List<(GameObject,int)>();
        allMember.AddRange(members);
        allMember.AddRange(enemies);

        List<((Character,int),float)> charafloat = new List<((Character,int), float)>();
        
        for(int i=0;i<allMember.Count;i++)
        {
            Character c = allMember[i].Item1.GetComponent<CharacterInstance>().GetMyCharacter();
            float randNum = Random.Range(0.75f , 1.5f);
            charafloat.Add(((c,allMember[i].Item2),randNum));
        }

        var sortedList = charafloat.OrderBy(x => x.Item1.Item1.GetParameter().speed * x.Item2).Reverse().ToList();

        List<(Character,int)> ans = new List<(Character, int)>();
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
                if(obj.GetComponent<CharacterInstance>().GetMyStatus() != Status.Death) ans.Add( (obj, obj.GetComponent<CharacterInstance>().GetId() ) );
            }
            return ans;
        }
        
    }

    //int turn = 1; //後で使う
    List<(Character,int)> turnList = new List<(Character, int)>();
    int currentTurnListIndex = 0;
    public async Awaitable Facilitator()
    {
        //ターン開始アニメーションを追加
        turnList = TurnJudge();
        await TurnView.Instance.LineupIcon(turnList);//ターンアイコンのアニメーションを追加

        for(currentTurnListIndex = 0; currentTurnListIndex < turnList.Count; currentTurnListIndex++)
        {
            var characterInt = turnList[currentTurnListIndex];
            currentId = characterInt.Item2;
            if (characterInt.Item1.GetEnemy())
            {
                await Members.Instance.GetEnemies()[characterInt.Item2].GetComponent<EnemyAbilitySelecter>().Select(characterInt.Item2);
            }
            else await AbilityController.Instance.ChooseAbility(characterInt.Item1);
            
            isTurnEnd = true;
            while (isTurnEnd)
            {
                await Awaitable.NextFrameAsync();
            }
            await TurnView.Instance.TurnEnd();
        }
    }
    public void DeleteCharacterToTurnList((Character, int) deleteCharacter)
	{
        Debug.Log($"DeleteCharacterToTurnList実行確認 引数 : {deleteCharacter.Item1.GetParameter().name}, {deleteCharacter.Item2}");
        var debugList = new List<string>();
        foreach(var a in turnList){debugList.Add($"Character : {a.Item1.GetParameter().name}, Int : {a.Item2}");}
        Debug.Log("turnLists { " + $"{string.Join(" | ", debugList)}" + " }");
        TurnView.Instance.ShowList();

		int turnListIndex = turnList.FindIndex(n => n.Item2 == deleteCharacter.Item2 && n.Item1.GetEnemy() == deleteCharacter.Item1.GetEnemy());
        Debug.Log($"turnListIndex : {turnListIndex}, currentTurnListIndex : {currentTurnListIndex}, indexCharacter : {turnList[turnListIndex].Item1.GetParameter().name}, next if : {turnListIndex >= currentTurnListIndex}");
        if(turnListIndex >= currentTurnListIndex)
        {
            Debug.Log("before DeleteTurnIcon");
            _ = TurnView.Instance.DeleteTurnIcon(turnListIndex);//fire and forget
            Debug.Log("after DeleteTurnIcon");
            turnList.RemoveAt(turnListIndex);
        }
        else Debug.Log("else log");
	}
    bool isTurnEnd = true;
    public void TurnEnd() => isTurnEnd = false;
    public int currentId {get; private set;}
}
