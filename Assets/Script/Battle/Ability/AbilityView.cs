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

    void Start()
    {
        i_abilityPanels[AbilityController.listPos.Body] = new List<RectTransform>();
        i_abilityPanels[AbilityController.listPos.Tail] = new List<RectTransform>();
        i_abilityPanels[AbilityController.listPos.Head] = new List<RectTransform>();
    }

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
                await CreatePanel(AbilityController.listPos.Body);
            break;

            case 2:
                await CreatePanel(AbilityController.listPos.Body);

                await CreatePanel(AbilityController.listPos.Tail);
                MoveDownArrow(AbilityController.listPos.Tail);
            break;

            case 3:
                await CreatePanel(AbilityController.listPos.Body);
                MoveDownArrow(AbilityController.listPos.Body);

                await CreatePanel(AbilityController.listPos.Tail);
                MoveDownArrow(AbilityController.listPos.Tail);

                await CreatePanel(AbilityController.listPos.Head);
                MoveDownArrow(AbilityController.listPos.Head);
            break;
        }

        void MoveDownArrow(AbilityController.listPos listPos)
        {
            int len = i_abilityPanels[listPos].Count-1;
            switch (listPos)
            {
                case AbilityController.listPos.Body:
                    i_abilityPanels[listPos][len].anchoredPosition = new Vector2(startX,yPos[5]);
                break;

                case AbilityController.listPos.Tail:
                    i_abilityPanels[listPos][len].anchoredPosition = new Vector2(startX,-distance+yPos[5]);
                break;

                case AbilityController.listPos.Head:
                    i_abilityPanels[listPos][len].anchoredPosition = new Vector2(startX,distance+yPos[5]);
                break;
            }
        }
        async Awaitable CreatePanel(AbilityController.listPos listPos)
        {
            int i = 0;
            switch (listPos)
            {
                case AbilityController.listPos.Body:

                    foreach(GameObject panel in abilityLists[listPos])
                    {
                        RectTransform i_panelUI = Instantiate(panel,renderCanvas).GetComponent<RectTransform>();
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
            Debug.Log(item.name);
            if(item.TryGetComponent<Menu>(out Menu menu))
            {
                if(cursorIndex == i)menu.OnImage();
                else menu.OffImage();
            }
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
            break;

            case AbilityController.listPos.Tail:
            //Headが存在しないパターンに備えてBodyを参照する
                await MoveLists(currentList , nextList , nextPos != AbilityController.listPos.Body);//この場合だけ、UpではなくDownを検出していることになるため、!=で反転させる
            break;
        }

        async Awaitable MoveLists(List<RectTransform> currentList , List<RectTransform> nextList , bool isUpMove)
        {
            int i = 0;
            const float time = 0.7f;
            if (isUpMove)
            {
                foreach(RectTransform panelUI in currentList)
                {
                    Vector2 goalPos = new Vector2(goalX , panelUI.anchoredPosition.y + distance);
                    panelUI.DOAnchorPos(goalPos , time);
                    i++;
                }
                i = 0;
                foreach (RectTransform panellUI in nextList)
                {
                    //FrameObjectを作って移動させた方が速そう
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
