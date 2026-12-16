using TMPro;
using UnityEngine;
using VContainer;

// 戦闘開始演出の冒頭に表示するクエスト名のView。
// 表示・非表示のタイミングはTimeline(BattleIntroDirector)のActivation Trackが持つため、
// このクラスはクエスト名をテキストへ流し込むことだけを担当する。
// Edit画面を経由せず戦闘シーン単体でPlayした場合などクエスト名が空のときは、
// 空欄の枠だけが出ないよう自身を非アクティブにする。
public class QuestName_View : MonoBehaviour
{
    [SerializeField] TMP_Text _questNameText; // クエスト名を表示するテキスト

    [Inject]
    public void Construct(BattleIntro_ViewModel viewModel)
    {
        if (string.IsNullOrEmpty(viewModel.QuestName))
        {
            gameObject.SetActive(false);
            return;
        }

        _questNameText.text = viewModel.QuestName;
    }
}
