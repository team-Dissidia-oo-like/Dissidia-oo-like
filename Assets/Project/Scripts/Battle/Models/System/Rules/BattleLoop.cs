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
// 敵の手番は最小限のAI(常に先頭のアビリティを、対象未指定=AbilityExecutor側のフォールバックで相手0番目に対して実行する)。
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
        AbilityMotionState abilityMotionState)
    {
        _turnManager = turnManager;
        _characters = battleMemberManager.Characters;
        _battleMenuManager = battleMenuManager;
        _statusEffectManager = statusEffectManager;
        _specialParameterManager = specialParameterManager;
        _turnOrderCalculator = turnOrderCalculator;
        _battleIntroState = battleIntroState;
        _abilityMotionState = abilityMotionState;
    }

    readonly TurnManager _turnManager;
    readonly IReadOnlyList<CharacterStatus> _characters;
    readonly BattleMenuManager _battleMenuManager;
    readonly StatusEffectManager _statusEffectManager;
    readonly SpecialParameterManager _specialParameterManager;
    readonly TurnOrderCalculator _turnOrderCalculator;
    readonly BattleIntroState _battleIntroState;
    readonly AbilityMotionState _abilityMotionState;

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

            if (actor.Team == CharacterTeam.Player)
            {
                await ExecutePlayerTurnAsync(actor, cancellation);
            }
            else
            {
                await ExecuteEnemyTurnAsync(actor, cancellation);
            }

            _turnManager.EndTurn(actor);

            await UniTask.Yield(cancellation);
        }
    }

    async UniTask ExecutePlayerTurnAsync(CharacterStatus actor, CancellationToken cancellation)
    {
        _battleMenuManager.StartSelection(actor, _characters);
        var selection = await WaitForSelectionAsync(cancellation);

        // SingleAllyのみAllyTargetを、それ以外(Single/All/AllAlly)は常設のEnemyTargetを使う
        var selectedTarget = selection.Ability.Target == AbilityTarget.SingleAlly
            ? selection.AllyTarget
            : selection.EnemyTarget;

        // 選択したアビリティアイコンの退場演出が完了してからモーションを再生する
        await WaitForAbilityMenuHiddenAsync(cancellation);

        AbilityExecutor.Execute(selection.Ability, actor, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, selectedTarget);
        await WaitForMotionFinishedAsync(cancellation);
    }

    // 最小限のAI: アビリティを持っていれば常に先頭のものを、対象は指定せずAbilityExecutor側の
    // フォールバック(相手0番目)に委ねて実行する。アビリティを持たない敵は何もしない。
    async UniTask ExecuteEnemyTurnAsync(CharacterStatus actor, CancellationToken cancellation)
    {
        // 選択したアビリティアイコンの退場演出が完了してからモーションを再生する
        await WaitForAbilityMenuHiddenAsync(cancellation);

        if (actor.Abilities.Count == 0) return;

        AbilityExecutor.Execute(actor.Abilities[0], actor, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState);
        await WaitForMotionFinishedAsync(cancellation);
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
