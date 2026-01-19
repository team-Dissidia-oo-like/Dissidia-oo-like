using UnityEngine;

public class Back : MenuAbstract
{

    public override void Select()
    {
        switch (CM_Key.Instance.getKey())
        {
            case "charactor":
                CM_Key.Instance.changeKey("home");
            break;

            case "enemyInfo":
                
                CM_Key.Instance.changeKey("home");
            break;
        }
    }
}
