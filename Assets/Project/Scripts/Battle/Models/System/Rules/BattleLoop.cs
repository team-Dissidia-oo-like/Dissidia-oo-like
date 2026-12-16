using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;

public enum BattleResult
{
    PlayerVictory,
    EnemyVictory,
}

// TurnManagerを実際に周回させ、いずれかの陣営が全滅するまでターンを進行させる。
// プレイヤーの手番ではBattleMenuManagerにアビリティ選択を開始させ、選択完了を待ってAbilityExecutorを実行する。
// 敵の手番はEnemyAbilitySelectorが選んだアビリティと対象を実行する。
public class BattleLoop
{
    public BattleLoop(
        TurnManager turnManager,
        BattleMemberManager battleMemberManager,
        BattleMenuManager battleMenuManager,
        StatusEffectManager statusEffectManager,
        SpecialParameterManager specialParameterManager,
        TurnOrderCalculator turnOrderCalculator,
        BattleIntroState battleIntroState,
        AbilityMotionState abilityMotionState,
        HpStopperManager hpStopperManager,
        HpStopperReleaseNoticeState hpStopperReleaseNoticeState,
        TotalDamagePopupState totalDamagePopupState,
        // 省略時はSystemRandomSourceを使うものを作る(BattleLoopを直接作る既存テストのため。本番はVContainerから注入する)
        EnemyAbilitySelector enemyAbilitySelector = null,
        // クリティカルの判定に使う乱数(D-214)。省略時はSystemRandomSourceを使う(BattleLoopを直接作る既存テストのため。本番はVContainerから注入する)
        IRandomSource random = null,
        // 省略時は使用回数を数えない(BattleLoopを直接作る既存テストのため。本番はVContainerから注入する)
        AbilityUseManager abilityUseManager = null,
        // 省略時はEXのチャージを数えない(EXはいつでも使える。BattleLoopを直接作る既存テストのため。本番はVContainerから注入する)
        ExChargeManager exChargeManager = null)
    {
        _turnManager = turnManager;
        _characters = battleMemberManager.Characters;
        _battleMenuManager = battleMenuManager;
        _statusEffectManager = statusEffectManager;
        _specialParameterManager = specialParameterManager;
        _turnOrderCalculator = turnOrderCalculator;
        _battleIntroState = battleIntroState;
        _abilityMotionState = abilityMotionState;
        _hpStopperManager = hpStopperManager;
        _hpStopperReleaseNoticeState = hpStopperReleaseNoticeState;
        _totalDamagePopupState = totalDamagePopupState;
        _enemyAbilitySelector = enemyAbilitySelector ?? new EnemyAbilitySelector(new SystemRandomSource());
        _abilityUseManager = abilityUseManager;
        _exChargeManager = exChargeManager;
        _random = random ?? new SystemRandomSource();
    }

    readonly TurnManager _turnManager;
    readonly IReadOnlyList<CharacterStatus> _characters;
    readonly BattleMenuManager _battleMenuManager;
    readonly StatusEffectManager _statusEffectManager;
    readonly SpecialParameterManager _specialParameterManager;
    readonly TurnOrderCalculator _turnOrderCalculator;
    readonly BattleIntroState _battleIntroState;
    readonly AbilityMotionState _abilityMotionState;
    readonly HpStopperManager _hpStopperManager;
    readonly HpStopperReleaseNoticeState _hpStopperReleaseNoticeState;
    readonly TotalDamagePopupState _totalDamagePopupState;
    readonly EnemyAbilitySelector _enemyAbilitySelector;
    readonly AbilityUseManager _abilityUseManager;
    readonly ExChargeManager _exChargeManager;
    readonly IRandomSource _random;

    public async UniTask<BattleResult> RunAsync(CancellationToken cancellation)
    {
        await WaitForIntroFinishedAsync(cancellation);

        while (true)
        {
            if (TryGetResult(out var result))
            {
                return result;
            }

            var actor = _turnManager.AdvanceTurn();
            await WaitForTurnDisplayReadyAsync(cancellation);

            // 手番の最初に、このキャラに付いたトラップを付いた順に発動する(D-159)。トラップで倒れたらこの手番は行動しない
            await ExecuteTrapsAsync(actor, cancellation);

            // トラップの後、行動の前に、このキャラに付いた風の恵みの回復を発動する。トラップで倒れていたら回復しない
            if (actor.IsAlive)
            {
                await ExecuteTurnStartHealAsync(actor, cancellation);
            }

            // 追加ターン(D-221): 三日月の兜を付けたキャラが弱点を突いたら、同じ手番のうちに行動処理をもう一度回す。
            // トラップなど手番の最初の処理は通さず、EndTurn(持続ターンの消化・ボルテージの増加・行動順の更新)は最後に1回だけ呼ぶ。
            // 追加ターンの行動では兜の判定をしないので、連鎖しない(D-222)
            var isExtraTurn = false;
            while (true)
            {
                var earnedExtraTurn = false;
                if (!actor.IsAlive)
                {
                    // 行動は飛ばすが、手番の終わり(持続ターンの消化・行動順の更新)は通常どおり通す
                }
                else if (actor.Team == CharacterTeam.Player)
                {
                    earnedExtraTurn = await ExecutePlayerTurnAsync(actor, !isExtraTurn, cancellation);
                }
                else
                {
                    earnedExtraTurn = await ExecuteEnemyTurnAsync(actor, !isExtraTurn, cancellation);
                }

                await ConfirmHpStopperMessagesAsync(cancellation);

                // 反撃などで本人が倒れた・戦闘が決着したときは、追加ターンを始めない
                if (!earnedExtraTurn || !actor.IsAlive || TryGetResult(out _)) break;

                // EndTurnを通らないので、前の技の終了時合計ダメージポップアップが消えるのを自分で待つ(消える前にアビリティ一覧が出ないように)
                await WaitForTotalDamagePopupGoneAsync(cancellation);
                _turnManager.BeginExtraTurn(actor);
                isExtraTurn = true;
            }

            // 加速を持っていれば、次の行動順を1つ上げる。EndTurn(持続ターンの消化)より前に行い、付いている最後の手番でも上げる
            TurnEndHastenExecutor.Apply(actor, _statusEffectManager, _turnOrderCalculator, _characters);
            _turnManager.EndTurn(actor);

            await UniTask.Yield(cancellation);
        }
    }

    // HPストッパーの発動(HPが初めてStopHpに達した)・解除をここで確定させる。いずれかが発生した
    // 場合は、終了時合計ダメージポップアップが消えるのを待ってから通知メッセージを表示し、
    // 表示が終わるまでターン進行を止める(EndTurnより前で止めることで、ターンアイコンの
    // 左シフトが演出の後になる)。発動と解除は同じ段について同一ターン中に両方起きることは無いため
    // (発動していない段の解除条件はそもそも評価されない)、単純に連結してよい。
    // 追加ターンの行動の後にも同じように確定させる(追加ターンの前に通知が出終わる)
    //
    // 解除が1件以上確定した場合は、通知の表示と同時に味方全員の全回復(HpStopperManager.CreateFullHealRequest)を
    // 再生し、通知と全回復の両方の演出が終わるまでターン進行を止める。同時に複数体が解除されても全回復は1回だけ
    async UniTask ConfirmHpStopperMessagesAsync(CancellationToken cancellation)
    {
        var activationMessages = _hpStopperManager.CollectActivationMessages();
        var releaseMessages = _hpStopperManager.CommitPendingReleases();
        var stopperMessages = activationMessages.Concat(releaseMessages).ToList();
        if (stopperMessages.Count > 0)
        {
            await WaitForTotalDamagePopupGoneAsync(cancellation);

            foreach (var message in stopperMessages)
            {
                _hpStopperReleaseNoticeState.RequestNotice(message);
            }

            var fullHealRequest = releaseMessages.Count > 0 ? _hpStopperManager.CreateFullHealRequest() : null;
            if (fullHealRequest.HasValue)
            {
                await UniTask.WhenAll(
                    WaitForStopperReleaseNoticeAsync(cancellation),
                    PlayRequestAsync(fullHealRequest.Value, cancellation));
            }
            else
            {
                await WaitForStopperReleaseNoticeAsync(cancellation);
            }
        }
    }

    // 戻り値は、この行動で追加ターンを得たか(canEarnExtraTurn=追加ターンの行動でなく、技を実行した後に三日月の兜が付いていて、弱点を突いた。D-222・D-272)
    async UniTask<bool> ExecutePlayerTurnAsync(CharacterStatus actor, bool canEarnExtraTurn, CancellationToken cancellation)
    {
        // 使用可否の判定に使う状態はBattleLoopが持つManager群から組み立てて渡す(BattleMenuManagerに状態効果を知らせないため)
        var context = new AbilityContext(actor, _characters, _statusEffectManager, _specialParameterManager, _abilityUseManager, _exChargeManager);
        _battleMenuManager.StartSelection(actor, _characters, context);
        var selection = await WaitForSelectionAsync(cancellation);

        // SingleAllyのみAllyTargetを、それ以外(Single/All/AllAlly)は常設のEnemyTargetを使う
        var selectedTarget = selection.Ability.Target == AbilityTarget.SingleAlly
            ? selection.AllyTarget
            : selection.EnemyTarget;

        // 選択したアビリティアイコンの退場演出が完了してからモーションを再生する
        await WaitForAbilityMenuHiddenAsync(cancellation);

        return await ExecuteAbilityAsync(selection.Ability, actor, selectedTarget, canEarnExtraTurn, cancellation);
    }

    // 選んだアビリティを実行し、モーション・追撃・予約の再生が終わるまで待つ。プレイヤー・敵の手番で共通。
    // 戻り値の意味はExecutePlayerTurnAsyncと同じ
    async UniTask<bool> ExecuteAbilityAsync(AbilityDataAsset ability, CharacterStatus actor, CharacterStatus selectedTarget, bool canEarnExtraTurn, CancellationToken cancellation)
    {
        var reservations = AbilityExecutor.Execute(ability, actor, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, selectedTarget, _random, _abilityUseManager);
        // EXのチャージは、すり替わる前の選んだアビリティで増減させる(D-262・D-263)。追撃の2回目では増減させない(1回の行動につき1回)
        _exChargeManager?.NotifyAbilityUsed(actor, ability);
        // 兜の有無は、Executeの後に確かめる。兜を自分に付ける技(憑依斬)自身でも、弱点を突けば追加ターンになる(D-272)。
        // 追撃の2回目の後には確かめ直さない
        var hasHelm = canEarnExtraTurn && _statusEffectManager.HasExtraTurnOnWeakness(actor.Id);
        await WaitForMotionFinishedAsync(cancellation);
        // 弱点を突いたかは、続く誘発トラップ・反撃の要求がHasHitWeaknessを下ろす前に、技のモーション終了直後に読む(D-225・D-229)
        var hitWeakness = _abilityMotionState.HasHitWeakness;

        // 追撃(D-256): 合計ダメージが消えてから、同じアビリティ・同じ選んだ相手でもう一度実行する。
        // 選んだ相手か本人が倒れていれば撃たない。2回目の予約は空で、1回目の予約を2回目の後に再生する(D-258)。
        // 1回目の合計ダメージは出さずに持ち越され、2回目の終わりに両方を足した合計が出る。撃たなかったときは1回目の合計をここで出す
        if (reservations.HasFollowUp)
        {
            await WaitForTotalDamagePopupGoneAsync(cancellation);
            if (!actor.IsAlive || (selectedTarget != null && !selectedTarget.IsAlive))
            {
                _abilityMotionState.ReleaseHeldTotalDamage();
            }
            else
            {
                // 待ち受けは要求より先に始める(演出が同じフレームで終わっても終了通知を取りこぼさないため)
                var finished = WaitForMotionFinishedAsync(cancellation);
                AbilityExecutor.Execute(ability, actor, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, selectedTarget, _random, _abilityUseManager, isFollowUp: true);
                await finished;
                // HasHitWeaknessは要求ごとに下ろされるので、2回目の直後にも読んで足し合わせる
                hitWeakness |= _abilityMotionState.HasHitWeakness;
            }
        }

        await PlayReservationsAsync(reservations, cancellation);
        return hasHelm && hitWeakness;
    }

    // トラップの要求を1つずつAbilityMotionStateに渡し、演出の終わりを待ってから次へ進む(AbilityMotionStateは1度に1つの要求が前提)。
    // 待ち受けは要求より先に始める(演出が同じフレームで終わっても終了通知を取りこぼさないため)
    async UniTask ExecuteTrapsAsync(CharacterStatus actor, CancellationToken cancellation)
    {
        var requests = TrapExecutor.CreateRequests(actor, _characters, _statusEffectManager);
        foreach (var request in requests)
        {
            await PlayRequestAsync(request, cancellation);
        }
    }

    // 手番の最初の回復(風の恵み)も、トラップと同じくAbilityMotionStateに要求を1つずつ渡し、演出の終わりを待つ
    async UniTask ExecuteTurnStartHealAsync(CharacterStatus actor, CancellationToken cancellation)
    {
        var requests = TurnStartHealExecutor.CreateRequests(actor, _statusEffectManager);
        foreach (var request in requests)
        {
            await PlayRequestAsync(request, cancellation);
        }
    }

    // 絶対の大魔導士によるトラップの誘発を、攻撃の演出が終わった後に予約の順で1つずつ発動する(ticket-324)。
    // 要求は再生の直前に作り、先に発動した誘発で倒れた敵のトラップは見送る。攻撃の終了時合計ダメージポップアップが
    // 表示中なら、消えるのを待ってから始める。手番の最初のトラップ(ExecuteTrapsAsync)からは誘発しない
    async UniTask PlayTriggeredTrapsAsync(IReadOnlyList<TrapTrigger> triggers, CancellationToken cancellation)
    {
        foreach (var trigger in triggers)
        {
            await WaitForTotalDamagePopupGoneAsync(cancellation);
            var request = TrapExecutor.CreateTriggeredRequest(trigger, _characters, _statusEffectManager);
            if (!request.HasValue) continue;
            await PlayRequestAsync(request.Value, cancellation);
        }
    }

    // 要求(トラップ・風の恵みの回復)を1つ再生し、演出の終わりを待つ。待ち受けは要求より先に始める(上記のとおり)
    async UniTask PlayRequestAsync(AbilityMotionRequest request, CancellationToken cancellation)
    {
        var finished = WaitForMotionFinishedAsync(cancellation);
        _abilityMotionState.RequestMotion(request);
        await finished;
    }

    // 使うアビリティと対象はEnemyAbilitySelectorが決める。選べるものが無ければ(null)何もしない
    // 戻り値の意味はExecutePlayerTurnAsyncと同じ
    async UniTask<bool> ExecuteEnemyTurnAsync(CharacterStatus actor, bool canEarnExtraTurn, CancellationToken cancellation)
    {
        // 選択したアビリティアイコンの退場演出が完了してからモーションを再生する
        await WaitForAbilityMenuHiddenAsync(cancellation);

        var context = new AbilityContext(actor, _characters, _statusEffectManager, _specialParameterManager, _abilityUseManager, _exChargeManager);
        var action = _enemyAbilitySelector.Select(actor, _characters, context);
        if (action == null) return false;

        return await ExecuteAbilityAsync(action.Ability, actor, action.Target, canEarnExtraTurn, cancellation);
    }

    // 攻撃のモーションが終わった後の予約を「誘発トラップ → 反撃」の順で再生する(D-229)。
    // 誘発トラップ・反撃はAbilityExecutor.Executeを通さないので、どちらも新たな誘発や反撃を起こさない。
    // 誘発トラップで倒れた攻撃者・反撃する側は、反撃の再生時の生死チェックで見送られる
    async UniTask PlayReservationsAsync(AbilityReservations reservations, CancellationToken cancellation)
    {
        await PlayTriggeredTrapsAsync(reservations.TrapTriggers, cancellation);
        await PlayCountersAsync(reservations.Counters, cancellation);
    }

    // 攻撃者の技のモーションが終わった後に、予約された反撃を対象の並び順に1人ずつ再生する(D-227・D-229)。
    // 攻撃の終了時合計ダメージポップアップが表示中なら、消えるのを待ってから始める。
    // 反撃する者か攻撃者が倒れていれば見送る(D-232)。要求は再生の直前に作る。
    // 待ち受けは要求より先に始める(演出が同じフレームで終わっても終了通知を取りこぼさないため)。
    // 反撃はExecuteCounterで要求するので、反撃の予約は生まれず、反撃は反撃を呼ばない(D-231)
    async UniTask PlayCountersAsync(IReadOnlyList<CounterReservation> counters, CancellationToken cancellation)
    {
        foreach (var counter in counters)
        {
            await WaitForTotalDamagePopupGoneAsync(cancellation);
            if (!counter.Counterer.IsAlive || !counter.Attacker.IsAlive) continue;

            var finished = WaitForMotionFinishedAsync(cancellation);
            AbilityExecutor.ExecuteCounter(counter.Ability, counter.Counterer, counter.Attacker, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, _random);
            await finished;
        }
    }

    // AbilityMotionState.OnMotionFinishedの次の1回の発火をUniTaskとして待つ(モーション再生完了まで次ターンに進まないようにする)
    UniTask WaitForMotionFinishedAsync(CancellationToken cancellation)
    {
        var tcs = new UniTaskCompletionSource();

        IDisposable subscription = null;
        subscription = _abilityMotionState.OnMotionFinished.Subscribe(_ =>
        {
            subscription?.Dispose();
            tcs.TrySetResult();
        });

        cancellation.Register(() =>
        {
            subscription?.Dispose();
            tcs.TrySetCanceled(cancellation);
        });

        return tcs.Task;
    }

    // BattleIntroState.IsFinishedがtrueになるまで待つ(戦闘開始演出でキャラクターの配置が完了するまで)
    UniTask WaitForIntroFinishedAsync(CancellationToken cancellation)
    {
        var tcs = new UniTaskCompletionSource();

        IDisposable subscription = null;
        subscription = _battleIntroState.IsFinished.Subscribe(isFinished =>
        {
            if (!isFinished) return;
            subscription?.Dispose();
            tcs.TrySetResult();
        });

        cancellation.Register(() =>
        {
            subscription?.Dispose();
            tcs.TrySetCanceled(cancellation);
        });

        return tcs.Task;
    }

    // TurnManager.IsTurnDisplayReadyがtrueになるまで待つ(ターン順ストリップの消化/シフト演出が完了するまで)
    UniTask WaitForTurnDisplayReadyAsync(CancellationToken cancellation)
    {
        var tcs = new UniTaskCompletionSource();

        IDisposable subscription = null;
        subscription = _turnManager.IsTurnDisplayReady.Subscribe(isReady =>
        {
            if (!isReady) return;
            subscription?.Dispose();
            tcs.TrySetResult();
        });

        cancellation.Register(() =>
        {
            subscription?.Dispose();
            tcs.TrySetCanceled(cancellation);
        });

        return tcs.Task;
    }

    // BattleMenuManager.IsAbilityMenuHiddenがtrueになるまで待つ(選択したアビリティの退場演出が完了するまで)
    UniTask WaitForAbilityMenuHiddenAsync(CancellationToken cancellation)
    {
        var tcs = new UniTaskCompletionSource();

        IDisposable subscription = null;
        subscription = _battleMenuManager.IsAbilityMenuHidden.Subscribe(isHidden =>
        {
            if (!isHidden) return;
            subscription?.Dispose();
            tcs.TrySetResult();
        });

        cancellation.Register(() =>
        {
            subscription?.Dispose();
            tcs.TrySetCanceled(cancellation);
        });

        return tcs.Task;
    }

    // TotalDamagePopupState.IsVisibleがfalseになるまで待つ(終了時合計ダメージポップアップが表示中でなければ
    // 待たずに即座に返る)。HPストッパーの解除通知が合計ダメージポップアップと重なって表示されるのを防ぐ
    UniTask WaitForTotalDamagePopupGoneAsync(CancellationToken cancellation)
    {
        if (!_totalDamagePopupState.IsVisible.CurrentValue)
        {
            return UniTask.CompletedTask;
        }

        var tcs = new UniTaskCompletionSource();

        IDisposable subscription = null;
        subscription = _totalDamagePopupState.IsVisible.Subscribe(isVisible =>
        {
            if (isVisible) return;
            subscription?.Dispose();
            tcs.TrySetResult();
        });

        cancellation.Register(() =>
        {
            subscription?.Dispose();
            tcs.TrySetCanceled(cancellation);
        });

        return tcs.Task;
    }

    // HpStopperReleaseNoticeState.IsPlayingがfalseになるまで待つ(HPストッパーの解除通知演出の完了待ち)
    UniTask WaitForStopperReleaseNoticeAsync(CancellationToken cancellation)
    {
        var tcs = new UniTaskCompletionSource();

        IDisposable subscription = null;
        subscription = _hpStopperReleaseNoticeState.IsPlaying.Subscribe(isPlaying =>
        {
            if (isPlaying) return;
            subscription?.Dispose();
            tcs.TrySetResult();
        });

        cancellation.Register(() =>
        {
            subscription?.Dispose();
            tcs.TrySetCanceled(cancellation);
        });

        return tcs.Task;
    }

    // BattleMenuManager.OnSelectionConfirmedの次の1回の発火をUniTaskとして待つ
    UniTask<BattleAbilitySelection> WaitForSelectionAsync(CancellationToken cancellation)
    {
        var tcs = new UniTaskCompletionSource<BattleAbilitySelection>();

        IDisposable subscription = null;
        subscription = _battleMenuManager.OnSelectionConfirmed.Subscribe(selection =>
        {
            subscription?.Dispose();
            tcs.TrySetResult(selection);
        });

        cancellation.Register(() =>
        {
            subscription?.Dispose();
            tcs.TrySetCanceled(cancellation);
        });

        return tcs.Task;
    }

    bool TryGetResult(out BattleResult result)
    {
        if (_characters.Where(c => c.Team == CharacterTeam.Enemy).All(c => !c.IsAlive))
        {
            result = BattleResult.PlayerVictory;
            return true;
        }
        if (_characters.Where(c => c.Team == CharacterTeam.Player).All(c => !c.IsAlive))
        {
            result = BattleResult.EnemyVictory;
            return true;
        }
        result = default;
        return false;
    }
}