using TMPro;
using UnityEngine;

// HPストッパー解除時の通知メッセージを表示するプレハブ(HpStopperReleaseNoticeObject)に貼るView。
// FieldCharacter_ParentViewが解除通知のたびにInstantiateし、Setupでメッセージを設定してから一定時間後に破棄する。
public class HpStopperReleaseNotice_View : MonoBehaviour
{
    [SerializeField] TMP_Text _messageText;

    public void Setup(string message)
    {
        _messageText.text = message;
    }
}
