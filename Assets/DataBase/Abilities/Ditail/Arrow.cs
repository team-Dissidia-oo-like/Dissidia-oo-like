using UnityEngine;
using DG.Tweening;
using System.Collections.Generic;

public class Arrow : Ability
{
    private enum Angle
    {
        Up,
        Down
    }

    [SerializeField] Angle angle;

    [SerializeField] Vector2 topPos , bodyPos , bottomPos;
    [SerializeField] float moveSpeed;
    public override void select()
    {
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
            var top = ans["top"];
            bodyRect.DOAnchorPos(topPos,moveSpeed);
            ans["top"] = ans["body"];

            bottomRect.DOAnchorPos(bodyPos,moveSpeed);
            ans["body"] = ans["bottom"];

            topRect.anchoredPosition = bottomPos;
            ans["bottom"] = top;
            break;
        }
        CreateAbilityList.Instance.setAbilityLists(ans);
    }
}
