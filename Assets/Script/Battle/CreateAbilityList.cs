using Unity.VisualScripting;
using UnityEngine;

public class CreateAbilityList : MonoBehaviour
{

    public static CreateAbilityList Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    [SerializeField] GameObject bodyFrame, topFrame, bottomFrame,arrowObj_u , arrowObj_d;//アビリティリストの大枠となるObject
    [SerializeField]private const float abi_Xpos = 300 , arrow_Ypos = 200;
    [SerializeField]private float[] abi_Ypos = {130 , 45 , -45 , -130};
    public async Awaitable CreateAL(Charactor c)
    {
        int i = 0 ,
            abilityCount = c.GetAbilities().Count;
        
        foreach(GameObject ability in c.GetAbilities())
        {
            if(i < 4) setElement(ability,bodyFrame.transform,abi_Ypos[i]);

            else if(i < 8) setElement(ability,bottomFrame.transform,abi_Ypos[i-4]);

            else if(i < 12) setElement(ability,topFrame.transform,abi_Ypos[i-8]);

            else Debug.Log("アビリティが13個以上あります");
            i++;
        }

        if(abilityCount <= 4)return;

        setElement(arrowObj_u , bodyFrame.transform , arrow_Ypos);
        setElement(arrowObj_d , bottomFrame.transform , -arrow_Ypos);
        
        if(abilityCount <= 8)return;

        setElement(arrowObj_d , bodyFrame.transform , -arrow_Ypos);
        setElement(arrowObj_u , bottomFrame.transform , arrow_Ypos);

        setElement(arrowObj_u , topFrame.transform , arrow_Ypos);
        setElement(arrowObj_d , topFrame.transform , -arrow_Ypos);

    }
    void setElement(GameObject insertObj , Transform frameObj , float yPos)
    {
        RectTransform arrowPos = Instantiate(insertObj , frameObj).GetComponent<RectTransform>();
        arrowPos.anchoredPosition = new Vector2(abi_Xpos , yPos);
    }
}
