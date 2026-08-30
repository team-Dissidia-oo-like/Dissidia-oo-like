using System.Collections.Generic;
using R3;
using UnityEngine;

// アビリティ実行時のモーション再生要求と、View側の進行通知を仲介する。
// BattleLoopはRequestMotionでモーション再生を要求し、OnMotionFinishedの発火を待ってから次のターンへ進む。
// モーション再生を担当するView側はOnMotionRequestedを購読して再生を開始し、
// 各ヒット・再生終了のAnimationEventからNotifyHit/NotifyMotionFinishedを呼ぶ。
// ダメージのHP反映は各ヒットのタイミング(NotifyHit)まで遅延させ、
// ダメージ表示とHPバーの減少が同じタイミングになるようにする。
public class AbilityMotionState
{
    readonly Subject<AbilityMotionRequest> _onMotionRequested = new();
    public Observable<AbilityMotionRequest> OnMotionRequested => _onMotionRequested;

    readonly Subject<int> _onHit = new();
    public Observable<int> OnHit => _onHit;

    readonly Subject<int> _onMotionFinished = new();
    public Observable<int> OnMotionFinished => _onMotionFinished;

    readonly Queue<AbilityHit> _pendingHits = new();
    int _totalDamage;

    // AbilityExecutorがアビリティ実行後に呼ぶ。この時点ではまだ対象のHPへ反映しない。
    // 前回のモーションがNotifyMotionFinishedを経ずに未消化のヒットを残したまま次のRequestMotionが呼ばれた場合、
    // そのヒット分のダメージが警告なくClearされて消えてしまうため警告を出す
    public void RequestMotion(AbilityMotionRequest request)
    {
        if (_pendingHits.Count > 0)
        {
            Debug.LogWarning($"{nameof(AbilityMotionState)}: {nameof(RequestMotion)}の時点で前回モーションの未消化のヒットが{_pendingHits.Count}件残っています。NotifyMotionFinishedを経ずに次のRequestMotionが呼ばれた可能性があります。");
        }
        _pendingHits.Clear();
        foreach (var hit in request.Hits)
        {
            _pendingHits.Enqueue(hit);
        }
        _totalDamage = 0;
        _onMotionRequested.OnNext(request);
    }

    // モーション再生View側が1ヒットのAnimationEventで呼ぶ。このタイミングで初めて対象のHPへダメージを反映する。
    // AnimationClip上のOnHitイベント数はAbilityのAttackCountと一致している必要があり、
    // 一致しない(=想定より多く呼ばれた)場合はダメージが反映されないまま無視されるため警告を出す
    public void NotifyHit()
    {
        if (_pendingHits.Count == 0)
        {
            Debug.LogWarning($"{nameof(AbilityMotionState)}: {nameof(NotifyHit)}がAttackCountを超えて呼ばれました。AnimationClip上のOnHitイベント数を確認してください。");
            return;
        }

        var hit = _pendingHits.Dequeue();
        foreach (var targetDamage in hit.TargetDamages)
        {
            targetDamage.Target.ApplyDamage(targetDamage.Damage);
        }
        _totalDamage += hit.DisplayDamage;
        _onHit.OnNext(hit.DisplayDamage);
    }

    // モーション再生View側が再生終了のAnimationEventで呼ぶ。
    // AnimationClip上のOnHitイベント数がAttackCountに満たない場合、未消化のヒットが残ったままになり
    // 該当分のダメージがHPへ反映されずに消えるため警告を出す
    public void NotifyMotionFinished()
    {
        if (_pendingHits.Count > 0)
        {
            Debug.LogWarning($"{nameof(AbilityMotionState)}: {nameof(NotifyMotionFinished)}の時点で未消化のヒットが{_pendingHits.Count}件残っています。AnimationClip上のOnHitイベント数がAttackCountに満たず、ダメージが反映されていません。");
        }
        _onMotionFinished.OnNext(_totalDamage);
    }
}

// モーション再生に必要な最小情報
public readonly struct AbilityMotionRequest
{
    public readonly string ActorId;
    public readonly string AbilityName;
    public readonly string MotionStateName;
    public readonly IReadOnlyList<AbilityHit> Hits;

    public AbilityMotionRequest(string actorId, string abilityName, string motionStateName, IReadOnlyList<AbilityHit> hits)
    {
        ActorId = actorId;
        AbilityName = abilityName;
        MotionStateName = motionStateName;
        Hits = hits;
    }
}

// 1ヒット分の情報。NotifyHit呼び出し時にTargetDamagesの内容をまとめてHPへ反映し、
// DisplayDamage(全対象合算値)をOnHitで通知する
public readonly struct AbilityHit
{
    public readonly int DisplayDamage;
    public readonly IReadOnlyList<AbilityHitTargetDamage> TargetDamages;

    public AbilityHit(int displayDamage, IReadOnlyList<AbilityHitTargetDamage> targetDamages)
    {
        DisplayDamage = displayDamage;
        TargetDamages = targetDamages;
    }
}

// 1ヒットにおける、1対象あたりのダメージ量
public readonly struct AbilityHitTargetDamage
{
    public readonly CharacterStatus Target;
    public readonly int Damage;

    public AbilityHitTargetDamage(CharacterStatus target, int damage)
    {
        Target = target;
        Damage = damage;
    }
}
