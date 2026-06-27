using System.Collections.Generic;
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
    public async Awaitable ChooseAbility(Charactor c)
    {
        List<GameObject> abilities = new List<GameObject>(c.GetAbilities());
        abilityList = SetAbilityList(abilities);

        activeMenu = abilityList[listPos.Body];
        activePos = listPos.Body;

        cursorIndex = 1;

        int oldCursor = cursorIndex ,//if(cursorIndex != oldCursor)を最初のWhileで確実に実行させるために-1を代入する
         cursorMax = activeMenu.Count -1;
        
        isSelect = true;

        AbilityView.Instance.PutAbilityLists(abilityList);
        await Awaitable.NextFrameAsync();
        AbilityView.Instance.UpdateImage(cursorIndex,activePos);
        AbilityView.Instance.SetTarget(true);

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
                cursorMax = activeMenu.Count -1;
                AbilityView.Instance.UpdateImage(cursorIndex , activePos);
            }
            if(target != oldTarget)
            {
                oldTarget = target;
                AbilityView.Instance.ChangeTarget((int)target);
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
    private float target = 0, oldTarget = -1;
    public float GetTarget() => target;
    void OnTarget(InputValue value)
    {
        int enemyCount = Members.Instance.GetEnemies().Count;
        target += value.Get<float>();
        if(target < 0)target = 0; 
        if(target >= enemyCount)target = enemyCount-1;
    }
    void OnFire() => AbilityView.Instance.GetAbilityPanels()[activePos][cursorIndex].GetComponent<Menu>().Select((int)target);
    
    public void EscapeWhile() => isSelect = false;//各アビリティのインスタンスからこのメソッドを呼ぶ
    //arrowの場合は呼ばれない

    [SerializeField] GameObject upArrow , downArrow;
    Dictionary<listPos,List<GameObject>> SetAbilityList(List<GameObject> abilities)
    {
        int abilityCount = abilities.Count;
        const int f = 4;
        Dictionary<listPos,List<GameObject>> ans = new Dictionary<listPos, List<GameObject>>();
        ans[listPos.Body] = new List<GameObject>(SetAbility(0));

        if(abilityCount > f)
        {
            ans[listPos.Tail] = new List<GameObject>(SetAbility(f));
            InsertArrow(listPos.Body,true);
            InsertArrow(listPos.Tail,false);
        }
        if(abilityCount > f*2)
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
                if(i < abilities.Count)answer.Add(abilities[i]);
                else break;
            }
            return answer;
        }
        void InsertArrow(listPos listPos , bool up)
        {
            if (up)ans[listPos].Insert(0,upArrow);
            else ans[listPos].Add(downArrow);
        }
    }

    public void ChangeActiveMenu(bool _isUp)
    {
        listPos currentPos = activePos;
        if(abilityList.ContainsKey(listPos.Head))//このifは3ページあるか否かを判定してる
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
        else
        {
            if(activePos == listPos.Body)activePos = listPos.Tail;
            else activePos = listPos.Body;
        }

        activeMenu = abilityList[activePos];
        cursorIndex = 1;
        AbilityView.Instance.UpdateImage(cursorIndex,activePos);//UIを更新

        AbilityView.Instance.ChengeList(currentPos , activePos);//viewでアニメーションを再生

    }

    public enum listPos
    {
        Head,
        Body,
        Tail
    }
}
