using UnityEngine;
using UnityEngine.SceneManagement;

// ポーズメニューで「リタイア」の最終確認が確定した際、Editシーンへ遷移するクラス。
// Edit→Battleシーン遷移仕組みの逆方向にあたるが、BattleSetupDataの読み書きは行わない
// (Edit側は次回Submit時に改めてSetされるため)。
public class BattleRetireService
{
    const string EditSceneName = "Edit";

    // BattlePauseMenuManager.Confirm(RetireConfirmで「リタイアする」選択時)から呼ばれる
    public void Retire()
    {
        // ポーズ中に呼ばれた場合でもEditシーンが止まったまま遷移しないよう、念のため復帰させる
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(EditSceneName, LoadSceneMode.Single);
    }
}
