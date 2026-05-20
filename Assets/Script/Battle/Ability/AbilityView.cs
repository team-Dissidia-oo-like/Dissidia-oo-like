using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using DG.Tweening;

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
    [SerializeField] RectTransform headFrame;
    [SerializeField] RectTransform bodyFrame;
    [SerializeField] RectTransform tailFrame;
    public async Awaitable PutAbilityLists(Dictionary<AbilityController.listPos , List<GameObject>> abilityLists )
    {
        const float startX = 550f , goalX = 300f , time = 0.18f;
        float[] yPos = {200 , 130 , 45 , -45 , -130 , -200};
        
        
        await CreatePanels();//アビリティパネルのインスタンスを生成

        /*右からアビリティリストが出てくるアニメーション
        foreach(RectTransform abilityRect in i_abilityPanels[activePos])
        {
            abilityRect.DOAnchorPos(new Vector2(goalX,abilityRect.anchoredPosition.y),time);
        } 
        */       

        async Awaitable CreatePanels()//ここのメソッドを後で参照方法を変える
        {
            List<AbilityController.listPos> keys = new List<AbilityController.listPos>(); 
            foreach(var pos in abilityLists.Keys) keys.Add(pos);

            switch (keys.Count)
            {
                case 1:
                    //abilityLists[AbilityController.listPos.Body];
                break;

                case 2:
                break;

                case 3:
                break;
            }
            void CreatePanel(List<GameObject> list)
            {
                
            }











            /*
            RectTransform frame = SwitchFrame(listPos);
            i_abilityPanels[listPos] = new List<RectTransform>();

            int i = 0;
            foreach(var ability in abilityLists[listPos])
            {
                RectTransform i_abilityPanel = Instantiate(ability,frame).GetComponent<RectTransform>();
                i_abilityPanel.anchoredPosition = new Vector2(startX,yPos[i]);
                i_abilityPanels[listPos].Add(i_abilityPanel);
                i++;
            }
            i_abilityPanels[listPos][i_abilityPanels[listPos].Count-1].anchoredPosition = new Vector2(startX,-200f);//DownArrowを強制的に一番下へ移動させる
            */
        }    
        
    }
    RectTransform SwitchFrame(AbilityController.listPos listPos)
    {
        RectTransform ans;
        switch (listPos)
        {
            case AbilityController.listPos.Head:
            ans = headFrame;
            break;

            case AbilityController.listPos.Body:
            ans = bodyFrame;
            break;

            case AbilityController.listPos.Tail:
            ans = tailFrame;
            break;

            default:
            ans = bodyFrame;
            break;
        }
        return ans;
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

    public async Awaitable ChengeList(AbilityController.listPos listPos = AbilityController.listPos.Body)
    {
        
    }




}
