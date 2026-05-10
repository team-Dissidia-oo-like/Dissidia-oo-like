using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class AbilityInterface : MonoBehaviour
{
    public static AbilityInterface Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    public async Awaitable ChooseAbility(Charactor c)
    {
        List<GameObject> abilities = new List<GameObject>();
        abilities = c.GetAbilities();
        

    }
    [SerializeField] GameObject upArrow , downArrow;
    Dictionary<listPos,List<GameObject>> SetAbilityList(List<GameObject> abilities)
    {
        int abilityCount = abilities.Count;const int f = 4;
        Dictionary<listPos,List<GameObject>> ans = new Dictionary<listPos, List<GameObject>>();
        ans[listPos.Body] = new List<GameObject>();

        switch (abilityCount)
        {
            case <= f:
            ans[listPos.Body] = SetAbility(listPos.Body , abilities);
            break;

            case <= f*2:
            ans[listPos.Body] = SetAbility(listPos.Body , abilities);
            ans[listPos.Tail] = SetAbility(listPos.Tail , abilities);
            //ここでArrowを追加するメソッドを呼ぶ
            break;

            case <= f*3:
            ans[listPos.Body] = SetAbility(listPos.Body , abilities);
            ans[listPos.Tail] = SetAbility(listPos.Tail , abilities);
            ans[listPos.Head] = SetAbility(listPos.Head , abilities);
            //ここでArrowを追加するメソッドを呼ぶ
            break;
        }


        return ans;
        List<GameObject> SetAbility(listPos ansPos , List<GameObject> abilities)
        {
            List<GameObject> ans = new List<GameObject>();
            switch (ansPos)
            {
                case listPos.Body:
                for(int i=0 ; i<f ; i++) ans.Add(abilities[i]);   
                break;

                case listPos.Tail:
                for(int i=f ; i<f*2 ; i++) ans.Add(abilities[i]);
                break;

                case listPos.Head:
                for(int i=f*2 ; i<f*3 ; i++) ans.Add(abilities[i]);
                break;
            }

            return ans;
        }
    }
    enum listPos
    {
        Head,
        Body,
        Tail
    }
}
