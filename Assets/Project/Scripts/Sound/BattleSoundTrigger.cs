using System;
using System.Collections.Generic;
using R3;

// 戦闘の出来事(メニュー操作・ヒット・回復)を購読し、BGM・SEを鳴らす。
// 画面揺れのSEは揺れと同じTimelineのAudioTrack、咆哮のSEはFieldCharacter_ParentViewが鳴らす。
// 誰からも依存注入されないため、BattleLifetimeScopeで明示的にResolveして構築を強制する
public class BattleSoundTrigger : IDisposable
{
    readonly ISoundPlayer _soundPlayer;
    readonly CompositeDisposable _disposables = new();

    public BattleSoundTrigger(
        BattleCursorSystem battleCursorSystem,
        StatusInspectCursorSystem statusInspectCursorSystem,
        BattleMenuManager battleMenuManager,
        BattlePauseState battlePauseState,
        BattlePauseMenuManager battlePauseMenuManager,
        BattleResultManager battleResultManager,
        AbilityMotionState abilityMotionState,
        ISoundPlayer soundPlayer)
    {
        _soundPlayer = soundPlayer;
        soundPlayer.PlayBgm(BgmId.Battle);

        PlayOn(battleCursorSystem.OnCursorMoved, SeId.CursorMove);
        PlayOn(statusInspectCursorSystem.OnCursorMoved, SeId.CursorMove);
        PlayOn(battlePauseMenuManager.OnCursorMoved, SeId.CursorMove);

        PlayOn(battleMenuManager.OnConfirmed, SeId.Confirm);
        PlayOn(statusInspectCursorSystem.OnConfirmed, SeId.Confirm);
        PlayOn(battlePauseMenuManager.OnConfirmed, SeId.Confirm);
        PlayOn(battleResultManager.OnConfirmed, SeId.Confirm);
        PlayOn(battleCursorSystem.OnEnemyTargetShortcut, SeId.Confirm);
        // Skip(1)は、購読した時点の値が流れてくる分を除くため
        PlayOn(battleCursorSystem.IsInspectingStatus.Skip(1).Where(isInspecting => isInspecting).AsUnitObservable(), SeId.Confirm);

        PlayOn(battleMenuManager.OnCanceled, SeId.Cancel);
        PlayOn(battlePauseMenuManager.OnCanceled, SeId.Cancel);
        PlayOn(battlePauseState.IsPaused.Skip(1).Where(isPaused => isPaused).AsUnitObservable(), SeId.Cancel);

        abilityMotionState.OnHit.Subscribe(OnHit).AddTo(_disposables);
    }

    void PlayOn(Observable<Unit> source, SeId id) =>
        source.Subscribe(_ => _soundPlayer.PlaySe(id)).AddTo(_disposables);

    // 全体攻撃・全体回復でも、1ヒットにつき同じSEは1回だけ鳴らす(同じ音が重なって割れないように)
    void OnHit(IReadOnlyList<AbilityHitTargetDamage> targetDamages)
    {
        bool hitsEnemy = false;
        bool hitsAlly = false;
        bool heals = false;
        foreach (var targetDamage in targetDamages)
        {
            if (targetDamage.Damage <= 0) continue;

            // 倒れている対象は回復しない(CharacterStatus.ApplyHeal)
            if (targetDamage.IsHeal) heals |= targetDamage.Target.IsAlive;
            else if (targetDamage.Target.Team == CharacterTeam.Enemy) hitsEnemy = true;
            else hitsAlly = true;
        }

        if (hitsEnemy) _soundPlayer.PlaySe(SeId.DamageToEnemy);
        if (hitsAlly) _soundPlayer.PlaySe(SeId.DamageToAlly);
        if (heals) _soundPlayer.PlaySe(SeId.Heal);
    }

    public void Dispose() => _disposables.Dispose();
}
