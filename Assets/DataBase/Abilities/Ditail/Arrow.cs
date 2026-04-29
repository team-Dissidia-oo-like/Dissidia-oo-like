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

    Vector2 topPos = new Vector2(0,400) , bodyPos  = new Vector2(0,0) , bottomPos  = new Vector2(0,-400);
    [SerializeField] float moveSpeed;
    
        GameObject topFram , bodyFrame , bottomFrame;

        RectTransform topRect , bodyRect , bottomRect;

        Dictionary<string,List<GameObject>> ans ;

    public override void select()
    {
        Debug.Log("ArrowのSelectを発火！");
        GameObject topFrame = CreateAbilityList.Instance.getFrame("top") ,
        bodyFrame = CreateAbilityList.Instance.getFrame("body") ,
        bottomFrame = CreateAbilityList.Instance.getFrame("bottom");

        RectTransform topRect = topFrame.GetComponent<RectTransform>(),
        bodyRect = bodyFrame.GetComponent<RectTransform>(),
        bottomRect = bottomFrame.GetComponent<RectTransform>();

        Dictionary<string,List<GameObject>> ans = CreateAbilityList.Instance.getAbilityLists();
        switch (angle)
        {
            case Angle.Up:
                StartCoroutine(UpMove());
            break;
        }
        CreateAbilityList.Instance.setAbilityLists(ans);
    }
    IEnumerator UpMove()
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