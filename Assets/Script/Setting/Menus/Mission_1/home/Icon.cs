using UnityEngine;

public class Icon : MenuAbstract
{
    [SerializeField] int myIndex;
    public override void Select()
    {
        MenuManager.Instance.SaveIndex(myIndex);//再びhomeに戻った際に、このindexから始まる
        CM_Key.Instance.changeKey("character");//Keyを変更

        bool first = true;
        foreach( GameObject r in MenuManager.Instance.gridMenus[1].row)
        {
            if(first == false) r.GetComponent<C_Icon>().SetDummy(GameMaster.Instance.GetMember());//すべてのC_IconのSetDummyを実行
            else first = false;
        }
    }
}
