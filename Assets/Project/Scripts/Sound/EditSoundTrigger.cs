using System;
using R3;

// 編成画面の出来事を購読し、BGM・SEを鳴らす。
// 誰からも依存注入されないため、EditLifetimeScopeで明示的にResolveして構築を強制する
public class EditSoundTrigger : IDisposable
{
    readonly CompositeDisposable _disposables = new();

    public EditSoundTrigger(EditCursorSystem editCursorSystem, EditMenuManager editMenuManager, ISoundPlayer soundPlayer)
    {
        soundPlayer.PlayBgm(BgmId.Edit);

        editCursorSystem.OnCursorMoved.Subscribe(_ => soundPlayer.PlaySe(SeId.CursorMove)).AddTo(_disposables);
        editMenuManager.OnConfirmed.Subscribe(_ => soundPlayer.PlaySe(SeId.Confirm)).AddTo(_disposables);
        editCursorSystem.OnCanceled.Subscribe(_ => soundPlayer.PlaySe(SeId.Cancel)).AddTo(_disposables);
    }

    public void Dispose() => _disposables.Dispose();
}
