using UnityEngine;
using DG.Tweening;
using System.Collections.Generic;
using System.Collections;
using Mono.Cecil.Cil;
using Unity.VisualScripting;
using System.Threading.Tasks;

public class Arrow : Ability
{
    private enum Angle
    {
        Up,
        Down
    }

    [SerializeField] Angle angle;

    [SerializeField] Vector2 topPos = new Vector2(0,400) , bodyPos  = new Vector2(0,0) , bottomPos  = new Vector2(0,-400);
    [SerializeField] float moveSpeed;
    
        GameObject topFrame , bodyFrame , bottomFrame;

    [SerializeField]    RectTransform topRect , bodyRect , bottomRect;

    public override void select()
    {
        Debug.Log("ArrowのSelectを発火！");
        topFrame = CreateAbilityList.Instance.getFrame("top") ;
        bodyFrame = CreateAbilityList.Instance.getFrame("body") ;
        bottomFrame = CreateAbilityList.Instance.getFrame("bottom");

        topRect = topFrame.GetComponent<RectTransform>();
        bodyRect = bodyFrame.GetComponent<RectTransform>();
        bottomRect = bottomFrame.GetComponent<RectTransform>();

        Dictionary<string,List<GameObject>> ans = CreateAbilityList.Instance.getAbilityLists();
        
        foreach(var i in ans)
        {
            Debug.Log("----- ansKey = "+i.Key+" ----");
            foreach(var v in i.Value)
            {
                Debug.Log("ansValue = "+v.name);
            }
            
        }
        switch (angle)
        {
            case Angle.Up:
                StartCoroutine(UpMove(ans));
            break;
        }
        CreateAbilityList.Instance.setAbilityLists(ans);
    }
    IEnumerator UpMove(Dictionary<string,List<GameObject>> ans)
    {
        var top = new List<GameObject> (ans["top"]);
            bodyRect.DOAnchorPos(topPos,moveSpeed);
            ans["top"] = ans["body"];

            bottomRect.DOAnchorPos(bodyPos,moveSpeed);
            ans["body"] = ans["bottom"];

            topRect.anchoredPosition = bottomPos;
            ans["bottom"] = top;

            yield return null;
    }

void putsList(List<GameObject> objects)
{
    foreach(var element in objects)
        {
            Debug.Log(element.name);
        }
}

}