using System.Collections.Generic;
using R3;

// HPストッパーが解除された際にプレイヤーへ表示する通知メッセージについて、Model側の要求とView側の
// 完了通知を仲介する。TotalDamagePopupStateやBattleIntroStateと同じ「Modelが要求を出し、Viewが演出して
// 完了を通知し返す」形を踏襲している。
// 同じアビリティで複数体のストッパーが同時に解除されうるため、メッセージはキューで保持して1件ずつ順番に
// 表示する。Viewが表示完了(NotifyNoticeFinished)を返すまで次のメッセージを発火しないため、
// 複数体が同時に解除されても表示自体は必ず1件ずつ・順番になる(重なって表示されることはない)
public class HpStopperReleaseNoticeState
{
    readonly Queue<string> _pendingMessages = new();

    readonly Subject<string> _onNoticeRequested = new();
    public Observable<string> OnNoticeRequested => _onNoticeRequested;

    readonly ReactiveProperty<bool> _isPlaying = new(false);
    public ReadOnlyReactiveProperty<bool> IsPlaying => _isPlaying;

    // messageをキューへ積む。表示中でなければそのまま次の1件の表示を開始する
    public void RequestNotice(string message)
    {
        _pendingMessages.Enqueue(message);
        if (!_isPlaying.CurrentValue)
        {
            PlayNext();
        }
    }

    // View側が1件分の表示を終えたときに呼ぶ。キューに次があればそれを表示し、無ければIsPlayingをfalseにする
    public void NotifyNoticeFinished()
    {
        PlayNext();
    }

    void PlayNext()
    {
        if (_pendingMessages.Count == 0)
        {
            _isPlaying.Value = false;
            return;
        }

        _isPlaying.Value = true;
        var message = _pendingMessages.Dequeue();
        _onNoticeRequested.OnNext(message);
    }
}
