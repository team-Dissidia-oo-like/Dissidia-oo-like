using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using DG.Tweening;
using Mono.Cecil.Cil;

public class AbilityView : MonoBehaviour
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
    }
    Dictionary<AbilityController.listPos , List<RectTransform>> i_abilityPanels = new Dictionary<AbilityController.listPos, List<RectTransform>>();
    [SerializeField] RectTransform renderCanvas;

    const float goalX = 300f , distance = 500f; 
    float[] yPos = {200 , 130 , 45 , -45 , -130 , -200};
    public async Awaitable PutAbilityLists(Dictionary<AbilityController.listPos , List<GameObject>> abilityLists )
    {
        const float time = 0.18f;
        
        await CreatePanels(abilityLists);//アビリティパネルのインスタンスを生成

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
    async Awaitable CreatePanels(Dictionary<AbilityController.listPos , List<GameObject>> abilityLists)
    {
        const float startX = 550f;

        List<AbilityController.listPos> keys = new List<AbilityController.listPos>(); 
        foreach(var pos in abilityLists.Keys) keys.Add(pos);

        switch (keys.Count)
        {
            case 1:
                CreatePanel(AbilityController.listPos.Body);
            break;

            case 2:
                CreatePanel(AbilityController.listPos.Body);
                CreatePanel(AbilityController.listPos.Tail);
            break;

            case 3:
                CreatePanel(AbilityController.listPos.Body);
                CreatePanel(AbilityController.listPos.Tail);
                CreatePanel(AbilityController.listPos.Head);
            break;
        }


        void CreatePanel(AbilityController.listPos listPos)
        {
            Debug.Log(abilityLists.Count);
            int i = 0;
            switch (listPos)
            {
                case AbilityController.listPos.Body:

                    foreach(var panel in abilityLists[listPos])
                    {
                        var i_panelUI = Instantiate(panel,renderCanvas).GetComponent<RectTransform>();
                        i_panelUI.anchoredPosition = new Vector2(startX,yPos[i]);
                        i_abilityPanels[listPos].Add(i_panelUI);
                        i++;
                    }
                break;

                case AbilityController.listPos.Head:
                    foreach(var panel in abilityLists[listPos])
                    {
                        var i_panelUI = Instantiate(panel,renderCanvas).GetComponent<RectTransform>();
                        i_panelUI.anchoredPosition = new Vector2(startX,yPos[i] + distance);
                        i_abilityPanels[listPos].Add(i_panelUI);
                        i++;
                    }
                break;

                case AbilityController.listPos.Tail:
                    foreach(var panel in abilityLists[listPos])
                    {
                        var i_panelUI = Instantiate(panel,renderCanvas).GetComponent<RectTransform>();
                        i_panelUI.anchoredPosition = new Vector2(startX,yPos[i] - distance);
                        i_abilityPanels[listPos].Add(i_panelUI);
                        i++;
                    }
                break;
            }
        }  
    }  

    public void UpdateImage(int cursorIndex , AbilityController.listPos activePos)
    {
        int i = 0;
        foreach (var item in i_abilityPanels[activePos])
            {
                if(cursorIndex == i)item.GetComponent<Menu>().OnImage();
                else item.GetComponent<Menu>().OffImage();
                i++;
            }
    }

    public async Awaitable ChengeList(AbilityController.listPos currentPos , AbilityController.listPos nextPos)
    {
        List<RectTransform> currentList = new List<RectTransform>(i_abilityPanels[currentPos]);
        List<RectTransform> nextList = new List<RectTransform>(i_abilityPanels[nextPos]);

        switch (currentPos)
            {
                case AbilityController.listPos.Head:

                await MoveLists(currentList , nextList , nextPos == AbilityController.listPos.Body);

                break;

                case AbilityController.listPos.Body:

                await MoveLists(currentList , nextList , nextPos == AbilityController.listPos.Tail);
                //Headが存在しないパターンに備えて相互にBodyとHeadを参照する
                break;

                case AbilityController.listPos.Tail:

                if(nextPos == AbilityController.listPos.Body)//Headが存在しないパターンに備えて相互にBodyとHeadを参照する
                {
                    
                }
                else
                {
                    
                }

                break;

                async Awaitable MoveLists(List<RectTransform> currentList , List<RectTransform> nextList , bool isUpMove)
                {
                    int i = 0;
                    const float time = 0.7f;
                    if (isUpMove)
                    {
                        foreach(RectTransform panelUI in currentList)
                        {
                            panelUI.DOAnchorPos(new Vector2(goalX,yPos[i]+distance) , time);
                            i++;
                        }
                        i = 0;
                        foreach (RectTransform panellUI in nextList)
                        {
                            panellUI.anchoredPosition = new Vector2(goalX,yPos[i]-distance);
                            panellUI.DOAnchorPos(new Vector2(goalX,yPos[i]),time);
                            i++;
                        }
                    }
                    else
                    {
                        foreach(RectTransform panelUI in currentList)
                        {
                            panelUI.DOAnchorPos(new Vector2(goalX,yPos[i]-distance) , time);
                            i++;
                        }
                        i = 0;
                        foreach (RectTransform panellUI in nextList)
                        {
                            panellUI.anchoredPosition = new Vector2(goalX,yPos[i]+distance);
                            panellUI.DOAnchorPos(new Vector2(goalX,yPos[i]),time);
                            i++;
                        }
                    }
                }
            }
    }




}
