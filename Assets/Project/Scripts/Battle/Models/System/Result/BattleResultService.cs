using UnityEngine.SceneManagement;

// 戦闘終了演出の確定入力を受けた際、Editシーンへ遷移するクラス。BattleRetireServiceと同型。
public class BattleResultService
{
    const string EditSceneName = "Edit";

    // BattleResultManagerが、決定入力を受けかつ勝敗確定済みの場合に呼ぶ
    public void ReturnToEdit()
    {
        SceneManager.LoadSceneAsync(EditSceneName, LoadSceneMode.Single);
    }
}
