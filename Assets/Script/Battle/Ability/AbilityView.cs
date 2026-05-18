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
    Dictionary<AbilityController.listPos , List<RectTransform>> abilityPanels = new Dictionary<AbilityController.listPos, List<RectTransform>>();
    [SerializeField] RectTransform headFrame;
    [SerializeField] RectTransform bodyFrame;
    [SerializeField] RectTransform tailFrame;
    AbilityController.listPos activePos = AbilityController.listPos.Body;
    public async Awaitable PutAbilityLists(Dictionary<AbilityController.listPos , List<GameObject>> abilityLists)
    {
        const float startX = 550f , goalX = 300f , time = 0.18f;
        float[] yPos = {200 , 130 , 45 , -45 , -130 , -200};
        
        await CreatePanels(activePos);//アビリティパネルのインスタンスを生成

        //右からアビリティリストが出てくるアニメーション
        foreach(RectTransform abilityRect in abilityPanels[activePos])
        {
            abilityRect.DOAnchorPos(new Vector2(goalX,abilityRect.anchoredPosition.y),time);
        }        

        async Awaitable CreatePanels(AbilityController.listPos listPos )
        {
            RectTransform frame = SwitchFrame(listPos);
            abilityPanels[listPos] = new List<RectTransform>();

            int i = 0;
            foreach(var ability in abilityLists[listPos])
            {
                RectTransform abilityPanel = Instantiate(ability,frame).GetComponent<RectTransform>();
                abilityPanel.anchoredPosition = new Vector2(startX,yPos[i]);
                abilityPanels[listPos].Add(abilityPanel);
                i++;
            }
            abilityPanels[listPos][abilityPanels[listPos].Count-1].anchoredPosition = new Vector2(startX,-200f);//DownArrowを強制的に一番下へ移動させる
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

    public void UpdateImage(int cursorIndex)
    {
        Debug.Log(cursorIndex);
        int i = 0;
        foreach (var item in abilityPanels[activePos])
            {
                if(cursorIndex == i)item.GetComponent<Menu>().OnImage();
                else item.GetComponent<Menu>().OffImage();
                i++;
            }
    }
}
