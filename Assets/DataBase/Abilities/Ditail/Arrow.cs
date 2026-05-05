using UnityEngine;
using DG.Tweening;
using System.Collections.Generic;
using System.Collections;
using Mono.Cecil.Cil;
using Unity.VisualScripting;
using System.Threading.Tasks;
using System.Linq;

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

    public override async Task select()
    {
        
        Debug.Log("ArrowのSelectを発火！");
        topFrame = CreateAbilityList.Instance.getFrame("top") ;
        bodyFrame = CreateAbilityList.Instance.getFrame("body") ;
        bottomFrame = CreateAbilityList.Instance.getFrame("bottom");

        topRect = topFrame.GetComponent<RectTransform>();
        bodyRect = bodyFrame.GetComponent<RectTransform>();
        bottomRect = bottomFrame.GetComponent<RectTransform>();

        Dictionary<string,List<GameObject>> ans = CreateAbilityList.Instance.getAbilityLists();

        
        switch (angle)
        {
            case Angle.Up:
                StartCoroutine(UpMove(ans));
            break;

            case Angle.Down:
                StartCoroutine(DownMOve(ans));
            break;
        }
        CreateAbilityList.Instance.setAbilityLists(ans);

    }
    IEnumerator UpMove(Dictionary<string,List<GameObject>> ans)
    {
        Debug.Log("ansCount = " + ans.Count);
        switch (ans.Count)
        {
            case 2:
                var body = new List<GameObject> (ans["body"]);

                bottomRect.DOAnchorPos(bodyPos,moveSpeed);
                ans["body"] = ans["bottom"];

                bodyRect.DOAnchorPos(topPos,moveSpeed);
                ans["bottom"] = body;
            break;

            case 3:
                var top = new List<GameObject> (ans["top"]);
               // var topF = topFrame;

                bodyRect.DOAnchorPos(topPos,moveSpeed);
                ans["top"] = ans["body"];
                CreateAbilityList.Instance.setTopF(bodyFrame);//top = body

                bottomRect.DOAnchorPos(bodyPos,moveSpeed);
                ans["body"] = ans["bottom"];
                CreateAbilityList.Instance.setBodyF(bottomFrame);//body = bottom

                topRect.anchoredPosition = bottomPos;
                CreateAbilityList.Instance.setBottomF(topFrame);//bottom = top(旧)
                ans["bottom"] = top;
            break;
        }

            yield return null;
    }
    IEnumerator DownMOve(Dictionary<string,List<GameObject>> ans)
    {
        Debug.Log("bottomrect = "+bottomRect.name +" | bodyRect = "+bodyRect.name+" | topRect = "+topRect.name);
        switch (ans.Count)
        {
            case 2:
                var body = new List<GameObject> (ans["body"]);

                bottomRect.DOAnchorPos(bottomPos,moveSpeed);
                ans["body"] = ans["bottom"];

                bodyRect.DOAnchorPos(bodyPos,moveSpeed);
                ans["bottom"] = body;

            break;

            case 3:
                var bottom = new List<GameObject> (ans["bottom"]);
               // var bottomF = bottomFrame;

                bodyRect.DOAnchorPos(bottomPos,moveSpeed);
                ans["bottom"] = ans["body"];
                CreateAbilityList.Instance.setBottomF(bodyFrame);

                topRect.DOAnchorPos(bodyPos,moveSpeed);
                ans["body"] = ans["top"];
                CreateAbilityList.Instance.setBodyF(topFrame);

                bottomRect.anchoredPosition = topPos;
                ans["top"] = bottom;
                CreateAbilityList.Instance.setTopF(bottomFrame);
            break;
        }

            yield return null;
    }

}