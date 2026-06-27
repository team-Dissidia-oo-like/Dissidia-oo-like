using System.Collections.Generic;
using System.Collections;
using Unity.Mathematics;
using UnityEngine;
using DG.Tweening;
using Mono.Cecil.Cil;
using UnityEngine.Tilemaps;
using System;
using System.Linq;

public class AbilityView : ViewModel
{
    public static AbilityView Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        i_abilityPanels[AbilityController.listPos.Body] = new List<RectTransform>();
        i_abilityPanels[AbilityController.listPos.Tail] = new List<RectTransform>();
        i_abilityPanels[AbilityController.listPos.Head] = new List<RectTransform>();
    }
    Dictionary<AbilityController.listPos , List<RectTransform>> i_abilityPanels = new Dictionary<AbilityController.listPos, List<RectTransform>>();
    public Dictionary<AbilityController.listPos , List<RectTransform>> GetAbilityPanels() => i_abilityPanels;
    [SerializeField] RectTransform i_headCanvas;
    [SerializeField] RectTransform i_bodyCanvas;
    [SerializeField] RectTransform i_tailCanvas;

    const float distance = 500f , goalX = 300f; 
    float[] yPos = {200 , 130 , 45 , -45 , -130 , -200};
    public void PutAbilityLists(Dictionary<AbilityController.listPos , List<GameObject>> abilityLists )
    {
        const float time = 0.12f;
        ResetCanvasPos();
        CreatePanels(abilityLists);//アビリティパネルのインスタンスを生成

        foreach(RectTransform abilityRect in i_abilityPanels[AbilityController.listPos.Body])
        {
            abilityRect.DOAnchorPos(new Vector2(goalX,abilityRect.anchoredPosition.y),time);
        } 
        
        if(i_abilityPanels.TryGetValue(AbilityController.listPos.Head , out List<RectTransform> headValue))
        {
            foreach(RectTransform i_panelUI in headValue) 
            {
                float myYpos = i_panelUI.anchoredPosition.y;
                i_panelUI.anchoredPosition = new Vector2(goalX,myYpos);
            }
        }
        if(i_abilityPanels.TryGetValue(AbilityController.listPos.Tail , out List<RectTransform> tailValue))
        {
            foreach(RectTransform i_panelUI in tailValue)
            {
                float myYpos = i_panelUI.anchoredPosition.y;
                i_panelUI.anchoredPosition = new Vector2(goalX,myYpos);
            }
        }
    }
    void CreatePanels(Dictionary<AbilityController.listPos , List<GameObject>> abilityLists)
    {
        const float startX = 550f;

        List<AbilityController.listPos> keys = new List<AbilityController.listPos>(); 
        foreach(var pos in abilityLists.Keys) keys.Add(pos);

        switch (keys.Count)
        {
            case 1:
                CreatePanel(AbilityController.listPos.Body, RequiredArrow.no_need);
            break;

            case 2:
                CreatePanel(AbilityController.listPos.Body, RequiredArrow.up);
                CreatePanel(AbilityController.listPos.Tail, RequiredArrow.down);
            break;

            case 3:
                CreatePanel(AbilityController.listPos.Body, RequiredArrow.up_and_down);
                CreatePanel(AbilityController.listPos.Tail, RequiredArrow.up_and_down);
                CreatePanel(AbilityController.listPos.Head, RequiredArrow.up_and_down);
            break;
        }

        void CreatePanel(AbilityController.listPos listPos, RequiredArrow requiredArrow)
        {
            RectTransform parentCanvas = i_bodyCanvas;
            switch (listPos)
            {
                case AbilityController.listPos.Head:
                i_abilityPanels[AbilityController.listPos.Head] = new List<RectTransform>();
                parentCanvas = i_headCanvas;
                break;

                case AbilityController.listPos.Body:
                i_abilityPanels[AbilityController.listPos.Body] = new List<RectTransform>();
                parentCanvas = i_bodyCanvas;
                break;

                case AbilityController.listPos.Tail:
                i_abilityPanels[AbilityController.listPos.Tail] = new List<RectTransform>();
                parentCanvas = i_tailCanvas;
                break;
            }

            int i;
            if(requiredArrow == RequiredArrow.up || requiredArrow == RequiredArrow.up_and_down)i = 0;
            else i = 1;

            DeletePanels(parentCanvas);
            parentCanvas.anchoredPosition = new Vector2(0, parentCanvas.anchoredPosition.y);

            foreach(GameObject panelObj in abilityLists[listPos])
            {
                RectTransform i_panelUI = Instantiate(panelObj,parentCanvas).GetComponent<RectTransform>();
                i_panelUI.anchoredPosition = new Vector2(startX,yPos[i]);
                i_abilityPanels[listPos].Add(i_panelUI);
                i++;
            }

            if(requiredArrow == RequiredArrow.down || requiredArrow == RequiredArrow.up_and_down)
            {
                int len = i_abilityPanels[listPos].Count-1;
                i_abilityPanels[listPos][len].anchoredPosition = new Vector2(startX , yPos[5]);
            }
        }  
        void DeletePanels(RectTransform parentCanvas)
        {
            if(parentCanvas.transform.childCount <= 0) return;
            for(int i=parentCanvas.transform.childCount-1;i >= 0; i--)
            {
                Destroy(parentCanvas.GetChild(i).gameObject);
            }
        }
    }  

    public void UpdateImage(int cursorIndex , AbilityController.listPos activePos)
    {
        int i = 0;
        foreach (var item in i_abilityPanels[activePos])
        {
            Menu menu = item.GetComponent<Menu>();
        
            if(cursorIndex == i)menu.OnImage();
            else menu.OffImage();
        
            i++;
        }
    }

    public void ChengeList(AbilityController.listPos currentPos , AbilityController.listPos nextPos)
    {
        const float time = 0.25f;
        Vector2 headPos = new Vector2(0,distance);
        Vector2 bodyPos = Vector2.zero;
        Vector2 tailPos = new Vector2(0,-distance);

        switch (currentPos)
        {
            case AbilityController.listPos.Head:
                if(nextPos == AbilityController.listPos.Body)//UpArrowだった場合
                {
                    i_headCanvas.DOAnchorPos(headPos,time);

                    i_bodyCanvas.anchoredPosition = tailPos;
                    i_bodyCanvas.DOAnchorPos(bodyPos,time);
                }
                else
                {
                    i_headCanvas.DOAnchorPos(tailPos,time);

                    i_tailCanvas.anchoredPosition = headPos;
                    i_tailCanvas.DOAnchorPos(bodyPos,time);
                }
            break;

            case AbilityController.listPos.Body:
                if(nextPos == AbilityController.listPos.Tail)//UpArrowだった場合
                {
                    i_bodyCanvas.DOAnchorPos(headPos,time);

                    i_tailCanvas.anchoredPosition = tailPos;
                    i_tailCanvas.DOAnchorPos(bodyPos,time);
                }
                else
                {
                    i_bodyCanvas.DOAnchorPos(tailPos,time);

                    i_headCanvas.anchoredPosition = headPos;
                    i_headCanvas.DOAnchorPos(bodyPos,time);
                }
            break;

            case AbilityController.listPos.Tail:
                if(nextPos == AbilityController.listPos.Head)//UpArrowだった場合
                {
                    i_tailCanvas.DOAnchorPos(headPos,time);

                    i_headCanvas.anchoredPosition = tailPos;
                    i_headCanvas.DOAnchorPos(bodyPos,time);
                }
                else
                {
                    i_tailCanvas.DOAnchorPos(tailPos,time);

                    i_bodyCanvas.anchoredPosition = headPos;
                    i_bodyCanvas.DOAnchorPos(bodyPos,time);
                }
            break;
        }
    
    }

    public async Awaitable ComfirmAbility(GameObject comfirmObj)
    {
        RectTransform parentCanvas = comfirmObj.transform.parent.GetComponent<RectTransform>();
        RectTransform rootCanvas = comfirmObj.transform.parent.parent.GetComponent<RectTransform>();
        RectTransform comfirmUI = comfirmObj.GetComponent<RectTransform>();

        comfirmUI.SetParent(rootCanvas, false);
        Vector2 goalPos = new Vector2(550f, parentCanvas.anchoredPosition.y);
        parentCanvas.DOAnchorPos(goalPos, 0.12f);

        await Awaitable.WaitForSecondsAsync(1.5f);

        comfirmUI.SetParent(parentCanvas, false);
        comfirmUI.anchoredPosition = new Vector2(550f, comfirmUI.anchoredPosition.y);
    }
    void ResetCanvasPos()
    {
        i_headCanvas.anchoredPosition = new Vector2(0, 500);
        i_bodyCanvas.anchoredPosition = Vector2.zero;
        i_tailCanvas.anchoredPosition = new Vector2(0, -500);
    }
    enum RequiredArrow
    {
        no_need,
        up,
        down,
        up_and_down
    }

    [SerializeField] RectTransform targetCanvas;
    [SerializeField] GameObject targetIcon;
    public void ChangeTarget(int target) => targetIcon.GetComponent<RectTransform>().anchoredPosition = SetUiLocalPos(enemiesObj[target], targetCanvas);
    public void SetTarget(bool isActive) => targetIcon.SetActive(isActive);
}
