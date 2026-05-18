using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

public class AbilityController : MonoBehaviour
{
    public static AbilityController Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    Dictionary<listPos,List<GameObject>> abilityList;
    int cursorIndex = 0;
    List<GameObject> activeMenu;
    public void SetActiveMenu(listPos listPos) => activeMenu = abilityList[listPos];
    public async Awaitable ChooseAbility(Charactor c)
    {
        List<GameObject> abilities = new List<GameObject>(c.GetAbilities());
        Debug.Log("debug");
        abilityList = SetAbilityList(abilities);
        Debug.Log("clear");
        activeMenu = new List<GameObject>(abilityList[listPos.Body]);
        cursorIndex = 0;

        int oldCursor = cursorIndex , cursorMax = activeMenu.Count -1;
        
        isSelect = true;

        await AbilityView.Instance.PutAbilityLists(abilityList);

        while (isSelect)
        {
            if(isUp)cursorIndex--;
            if(isDown)cursorIndex++;



            if(cursorIndex > cursorMax)cursorIndex = 0;
            if(cursorIndex < 0)cursorIndex = cursorMax;
            if(cursorIndex != oldCursor)UpdateList();
            await Awaitable.NextFrameAsync();
        }



        void UpdateList()//この処理はViewでしたほうがいい（しないといけない）
        {
            oldCursor = cursorIndex;
            int i=0;
            foreach (var item in activeMenu)
            {
                if(cursorIndex == i)item.GetComponent<Menu>().OnImage();
                else item.GetComponent<Menu>().OffImage();
                i++;
            }
        }
    }
    bool isUp = false , isDown = false , isRight = false , isLeft = false ,isSelect = true;
    void OnMove(InputValue inputValue)
    {
        var axis = inputValue.Get<Vector2>();
        if(axis.x > 0.5f)isRight = true;
        else isRight = false;

        if(axis.x < -0.5f)isLeft = true;
        else isLeft = false;

        if(axis.y > 0.5f)isUp = true;
        else isUp = false;

        if(axis.y < -0.5f)isDown = true;
        else isDown = false;
    }
    void OnFire() => activeMenu[cursorIndex]?.GetComponent<Menu>().Select();
    
    public void EscapeWhile() => isSelect = false;//各アビリティのインスタンスからこのメソッドを呼ぶ
    //arrowの場合は呼ばれない

    [SerializeField] GameObject upArrow , downArrow , emptyObj;
    Dictionary<listPos,List<GameObject>> SetAbilityList(List<GameObject> abilities)
    {
        int abilityCount = abilities.Count;
        const int f = 4;
        Dictionary<listPos,List<GameObject>> ans = new Dictionary<listPos, List<GameObject>>();
        ans[listPos.Body] = new List<GameObject>(SetAbility(0));

        if(abilityCount >= f)
        {
            ans[listPos.Tail] = new List<GameObject>(SetAbility(f));
            InsertArrow(listPos.Body,true);
            InsertArrow(listPos.Tail,false);
        }
        if(abilityCount >= f*2)
        {
            ans[listPos.Head] = new List<GameObject>(SetAbility(f*2));
            InsertArrow(listPos.Body,false);
            InsertArrow(listPos.Tail,true);

            InsertArrow(listPos.Head,true);
            InsertArrow(listPos.Head,false);
        }

        return ans;
        List<GameObject> SetAbility(int start)
        {
            List<GameObject> answer = new List<GameObject>();
            for(int i=start;i<start+f;i++)
            {
                try
                {
                    answer.Add(abilities[i]);
                }
                catch
                {
                    answer.Add(emptyObj);
                }
            }
            return answer;
        }
        void InsertArrow(listPos listPos , bool up)
        {
            if (up)ans[listPos].Insert(0,upArrow);
            else ans[listPos].Add(downArrow);
        }
    }
    public enum listPos
    {
        Head,
        Body,
        Tail
    }
}
