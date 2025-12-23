using UnityEngine;

public class E_Icon : MenuAbstract
{
    [SerializeField] int myIndex;
    public override void Select()
    {
        MenuManager.Instance.setRestartIndex(myIndex);;
        CM_Key.Instance.changeKey("enemyInfo");
    }
}
