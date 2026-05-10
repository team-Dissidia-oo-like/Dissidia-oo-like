using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Submit : MenuAbstract
{

    public override void Select()
    {
        if(IsStart()) StartCoroutine(LoadDcene());
    }
    private bool IsStart()//バトルメンバーが全員nullだったらfalseになる関数
    {
        bool ans = true;
        int i = 0;
        GameObject[] members = GameMaster.Instance.GetMember();

        foreach(GameObject member in members)
        {
            if(member == null)i++;
        }
        if(i == members.Length)ans = false;
        return ans;
    }
    private IEnumerator LoadDcene()
    {
        yield return null;
        SceneManager.LoadScene("mission1-battle");
    }
    
}
