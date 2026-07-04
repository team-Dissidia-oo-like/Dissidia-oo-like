public class Back : MenuAbstract
{

    public override void Select()
    {
        switch (CM_Key.Instance.getKey())
        {
            case "character":
                CM_Key.Instance.changeKey("home");
            break;

            case "enemyInfo":
                
                CM_Key.Instance.changeKey("home");
            break;
        }
    }
}
