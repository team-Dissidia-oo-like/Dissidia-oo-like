using System;
using System.Collections.Generic;
using System.Linq;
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

    bool isUp = false , isDown = false , isRight = false , isLeft = false , isSelecting = true;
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
        if(target > TurnMnager.Instance.GetEnemies().Count)target = 0;

        Debug.Log(target);
    }
    [SerializeField]private int cursorIndex = 0; public int GetIndex() => cursorIndex;
    [SerializeField] List<GameObject> menu, bodyMenu , bottomMenu , topMenu; 

    public void setMenu(List<GameObject> objects) => menu = objects;
    
    [SerializeField] Dictionary<string,List<GameObject>> allAbility;
    [SerializeField] RectTransform cRect;
    public async Awaitable FeatureTurn()
    {

        allAbility = CreateAbilityList.Instance.getAbilityLists();
        menu = allAbility["body"];
        
        isSelecting = true;

        int maxIndex = menu.Count;//countは1から数えるので1を引く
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
            if(cursorIndex >= maxIndex)cursorIndex = maxIndex-1;
            if(cursorIndex != oldCurosr)UpdateCursor();//indexが更新されたら発火

            await Awaitable.NextFrameAsync();//1フレーム待機
        
        }
        Debug.Log("whileを脱出");
    }

    void OnFire()
    {
        menu[cursorIndex].GetComponent<Ability>().select();

        if(cursorIndex == 0 || cursorIndex == menu.Count)
        {
            isSelecting = true;

        }
        else isSelecting = false;
    }
    private void UpdateCursor()
    {
        int i = 0;
        foreach(GameObject menuElement in menu)
   
       {
            if(cursorIndex == i)
            {
                cRect.anchoredPosition = menuElement.GetComponent<RectTransform>().anchoredPosition;
                menuElement.GetComponent<Ability>().OnImage();
            }
            else menuElement.GetComponent<Ability>().OffImage();
            i++;
        }
    }


}
