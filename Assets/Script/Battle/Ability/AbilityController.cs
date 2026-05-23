using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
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
    listPos activePos = listPos.Body;


    private AwaitableCompletionSource pauseSource = null;
    private bool isPaused = false;
    void PauseLoop()
    {
        if (isPaused) return; // すでに止まってたら何もしない

        isPaused = true;
        // 待機用の「未完了の手紙箱」を新しく作成する
        pauseSource = new AwaitableCompletionSource();
    }
    void ResumeLoop()
    {
        if (!isPaused) return; // 動いているなら何もしない

        isPaused = false;
        
        // 「完了したよ！」とスタンプを押す
        pauseSource?.SetResult(); 
        pauseSource = null; // 使い終わったので空にする
    } 
    public async Awaitable ChooseAbility(Charactor c)
    {
        List<GameObject> abilities = new List<GameObject>(c.GetAbilities());
        abilityList = SetAbilityList(abilities);
        activeMenu = new List<GameObject>(abilityList[listPos.Body]);
        cursorIndex = 0;

        int oldCursor = cursorIndex , cursorMax = activeMenu.Count -1;
        
        isSelect = true;

        await AbilityView.Instance.PutAbilityLists(abilityList);

        while (isSelect)
        {
            if(isUp)
            {
                cursorIndex--;
                isUp = false;
            }
            if(isDown)
            {
                cursorIndex++;
                isDown = false;
            }



            if(cursorIndex > cursorMax)cursorIndex = 0;
            if(cursorIndex < 0)cursorIndex = cursorMax;
            if(cursorIndex != oldCursor)
            {
                oldCursor = cursorIndex;
                AbilityView.Instance.UpdateImage(cursorIndex , activePos);
            }

            if (isPaused && pauseSource != null)
            {
                Debug.Log("While停止中！");
                await pauseSource.Awaitable;//一時停止
                cursorIndex = 1;
            }
            await Awaitable.NextFrameAsync();
        }
    }
    bool isUp = false , isDown = false , isRight = false , isLeft = false ,isSelect = true;
    void OnMove(InputValue inputValue)
    {
        var axis = inputValue.Get<Vector2>();
        if(axis.x > 0.5f)isRight = true;

        if(axis.x < -0.5f)isLeft = true;

        if(axis.x == 0)
        {
            isRight = false;
            isLeft = false;
        }

        if(axis.y > 0.5f)isUp = true;

        if(axis.y < -0.5f)isDown = true;

        if(axis.y == 0)
        {
            isUp = false;
            isDown = false;
        }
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

    public async Awaitable ChangeActiveMenu(bool _isUp)
    {
        listPos currentPos = activePos;
        if(abilityList.ContainsKey(listPos.Head))
        {
            if(activePos == listPos.Body)activePos = listPos.Tail;
            else activePos = listPos.Body;
        }
        else
        {
            /*
            ここでいうabilityList[activePos]は、初期状態でそのポジションにいたアビリティリストのこと。
            activePosにいるリストは、現在BodyPosにいるリストのこと。
            基本的にactivePosにいるlistPosが今ユーザーが見ているリストになる。

            activePosが各状況の時に、上矢印、下矢印を押した際のパターンが以下のSwitchになる。
            */
            switch (activePos)
            {
                case listPos.Head:
                    if(_isUp)activePos = listPos.Body;
                    else activePos = listPos.Tail;
                break;

                case listPos.Body:
                    if(_isUp)activePos = listPos.Tail;
                    else activePos = listPos.Head;
                break;

                case listPos.Tail:
                    if(_isUp)activePos = listPos.Head;
                    else activePos = listPos.Body;
                break;
            }
        }
        
        //PauseLoop();//Whileループを一時停止

        activeMenu = abilityList[activePos];

        await AbilityView.Instance.ChengeList(currentPos , activePos);//viewでアニメーションを再生

        ResumeLoop();//Whileループを再開

    }

    public enum listPos
    {
        Head,
        Body,
        Tail
    }
}
