using UnityEngine;

public class E_Icon : MenuAbstract
{
    [SerializeField] int myIndex;
    public override void Select()
    {
        MenuManager.Instance.SaveIndex(myIndex);//homeに戻った際のIndexを保存
        MenuManager.Instance.setEnemyID(myIndex);//MenuManagerでmyIndexをIdとして取得する
        CM_Key.Instance.changeKey("enemyInfo");
    }
}
