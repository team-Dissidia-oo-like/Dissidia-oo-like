using UnityEngine;

public class C_Icon : MenuAbstract
{
    [SerializeField] private string myName;
    public string getName() => myName;//他のクラスからmyNameを取得するための関数
    public override void Select()
    {
        CM_Key.Instance.changeKey("home");//Keyを変更
        
        MenuManager.Instance.setName(myName);//GameMasterにmyNameを渡す関数がMenuManagerにある為、MenuManagerにmyNameを渡す
    }
}
