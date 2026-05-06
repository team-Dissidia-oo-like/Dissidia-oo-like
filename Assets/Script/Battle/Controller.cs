using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro.EditorUtilities;
using UnityEngine;
using UnityEngine.InputSystem;

public class Controller : MonoBehaviour
{
    public static Controller Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    bool isUp = false , isDown = false , isRight = false , isLeft = false , isSelecting = true , isArrow = false;
    void OnMove(InputValue value)
    {
        Vector2 axis = value.Get<Vector2>();

        if(axis.x > 0.5f)isRight = true;
        else isRight = false;

        if(axis.x < -0.5f)isLeft = true;
        else isLeft = false;

        if(axis.y > 0.5f)isUp = true;
        else isUp = false;

        if(axis.y < -0.5f)isDown = true;
        else isDown = false;
    }
    private float target = 0;
        public float GetTarget() => target;
    void OnTarget(InputValue value)
    {
        target += value.Get<float>();//intだとエラーでます

        if(target < 0)target = 1; 
        if(target > BattleMaster.Instance.GetEnemyCharactors().Count)target = 0;

        Debug.Log(target);
    }
    [SerializeField]private int cursorIndex = 0; public int GetIndex() => cursorIndex;
    [SerializeField] List<GameObject> menu, bodyMenu , bottomMenu , topMenu; 

    public void setMenu(List<GameObject> objects) => menu = objects;
    
    [SerializeField] Dictionary<string,List<GameObject>> allAbility;
    //[SerializeField] RectTransform cRect;
    public async Awaitable FeatureTurn()
    {

        setBodyMenu();

        int maxIndex = menu.Count-1;//countは1から数えるので1を引く
        //switch 
        while (isSelecting)
        {
            int oldCurosr = cursorIndex;
        
            if (isUp)
            {
                cursorIndex--;
                isUp = false;
            }
            else if (isDown)
            {
                cursorIndex++;
                isDown = false;
            }
            else if (isLeft)
            {
                
            }



            if(cursorIndex < 0)cursorIndex = 0;
            if(cursorIndex >= maxIndex)cursorIndex = maxIndex;
            if(cursorIndex != oldCurosr)UpdateCursor();//indexが更新されたら発火

            if(isArrow) { setBodyMenu();await Awaitable.WaitForSecondsAsync(0.5f);}

            await Awaitable.NextFrameAsync();//1フレーム待機
        
        }
        Debug.Log("whileを脱出");

        

        void setBodyMenu()
        {
            
            allAbility = CreateAbilityList.Instance.getAbilityLists();
            menu = allAbility["body"];
            
            isSelecting = true;isArrow = false;
            if(allAbility.Count == 2 && allAbility["body"][0].GetComponent<Ability>().isAbility)cursorIndex = 0;
            else cursorIndex = 1;
            UpdateCursor();
        }
    }
    
    async Task OnFire()
    {
        _ = menu[cursorIndex].GetComponent<Ability>().select();
        Debug.Log("index = "+cursorIndex +" | "+"count = "+menu.Count);
        
        if(cursorIndex == 0 || cursorIndex == menu.Count-1) isArrow = true;
        else isSelecting = false;
        
    }
    private void UpdateCursor()
    {
        int i = 0;
        foreach(GameObject menuElement in menu)
   
       {
            if(cursorIndex == i)
            {
                //cRect.anchoredPosition = menuElement.GetComponent<RectTransform>().anchoredPosition;
                menuElement.GetComponent<Ability>().OnImage();
            }
            else menuElement.GetComponent<Ability>().OffImage();
            i++;
        }
    }


}
