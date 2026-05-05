using System.Collections.Generic;
using DG.Tweening;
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
    public void setBodyF(GameObject x) => bodyFrame = x;
    public void setBottomF(GameObject x) => bottomFrame = x;
    public void setTopF(GameObject x) => topFrame = x;
    public GameObject getFrame(string key)
    {
        GameObject ans = null;
        switch (key)
        {
            case "body":
            ans = bodyFrame;
            break;

            case "top":
            ans = topFrame;
            break;

            case "bottom":
            ans = bottomFrame;
            break;
        }

        return ans;
    }
    [SerializeField]private const float abi_Xpos = 300 , arrow_Ypos = 200;
    [SerializeField]private float[] abi_Ypos = {130 , 45 , -45 , -130};
    private Dictionary<string,List<GameObject>> abilityLists = new Dictionary<string, List<GameObject>>();
    
    
    public Dictionary<string,List<GameObject>> getAbilityLists() => abilityLists;
    public Dictionary<string,List<GameObject>> setAbilityLists(Dictionary<string,List<GameObject>> keyValues) => abilityLists = keyValues;
    public async Awaitable CreateAL(Charactor c)
    {
        RectTransform bodyRect , topRect , bottomRect;
        const float xPos = 300;
        bodyRect = bodyFrame.GetComponent<RectTransform>();
        bodyRect.anchoredPosition = new Vector2(xPos,bodyRect.anchoredPosition.y);

        topRect = topFrame.GetComponent<RectTransform>();
        topRect.anchoredPosition = new Vector2(xPos,topRect.anchoredPosition.y); 

        bottomRect = bottomFrame.GetComponent<RectTransform>();
        bottomRect.anchoredPosition = new Vector2(xPos,bottomRect.anchoredPosition.y);



        await Awaitable.WaitForSecondsAsync(2);
        int i = 0 ,
            abilityCount = c.GetAbilities().Count;

        abilityLists["body"] = new List<GameObject>();
        abilityLists["bottom"] = new List<GameObject>();
        abilityLists["top"] = new List<GameObject>();

//        Debug.Log(abilityLists["body"]);
        
        foreach(GameObject ability in c.GetAbilities())
        {
            if(i < 4) abilityLists["body"].Add(setElement(ability,bodyFrame.transform,abi_Ypos[i]));

            else if(i < 8) abilityLists["bottom"].Add(setElement(ability,bottomFrame.transform,abi_Ypos[i-4]));

            else if(i < 12) abilityLists["top"].Add(setElement(ability,topFrame.transform,abi_Ypos[i-8]));

            else Debug.Log("アビリティが13個以上あります");
            i++;
        }

        if(abilityCount <= 4)
        {
            abilityLists.Remove("top");
            abilityLists.Remove("bottom");
            return;
        }

        abilityLists["body"].Insert(0,setElement(arrowObj_u , bodyFrame.transform , arrow_Ypos));
        abilityLists["bottom"].Add(setElement(arrowObj_d , bottomFrame.transform , -arrow_Ypos));
        
        if(abilityCount <= 8)
        {
            abilityLists.Remove("top");
            return;
        }
        abilityLists["body"].Add(setElement(arrowObj_d , bodyFrame.transform , -arrow_Ypos));
        abilityLists["bottom"].Insert(0,setElement(arrowObj_u , bottomFrame.transform , arrow_Ypos));

        abilityLists["top"].Insert(0,setElement(arrowObj_u , topFrame.transform , arrow_Ypos));
        abilityLists["top"].Add(setElement(arrowObj_d , topFrame.transform , -arrow_Ypos));

        //アビリティリストが画面内に入ってくるアニメーション↓
        Vector2 goalPos(RectTransform rect) => new Vector2(0,rect.anchoredPosition.y);
        bodyRect.DOAnchorPos(goalPos(bodyRect),0.12f);
        bottomRect.DOAnchorPos(goalPos(bottomRect),0.12f);
        topRect.DOAnchorPos(goalPos(topRect),0.12f);

    }
    GameObject setElement(GameObject insertObj , Transform frameObj , float yPos)
    {
        GameObject elementObj = Instantiate(insertObj , frameObj);

        RectTransform arrowPos = elementObj.GetComponent<RectTransform>();
        arrowPos.anchoredPosition = new Vector2(abi_Xpos , yPos);

        return elementObj;
    }
    void Update()
    {
        if(Input.GetKeyDown(KeyCode.K))foreach(var x in getAbilityLists())
        {
            foreach(var y in x.Value)
            {
                Debug.Log("Key = "+x.Key+" value = "+y);
            }
        }
    }
}
