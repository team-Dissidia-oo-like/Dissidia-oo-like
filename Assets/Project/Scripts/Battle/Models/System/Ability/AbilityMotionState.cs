using System;
using System.Collections.Generic;
using System.Linq;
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

    // 1ヒットぶんの、ターゲットごとのダメージ内訳を通知する
    readonly Subject<IReadOnlyList<AbilityHitTargetDamage>> _onHit = new();
    public Observable<IReadOnlyList<AbilityHitTargetDamage>> OnHit => _onHit;

    // モーション全体(全ヒット)を通じて対象ごとに与えた合計ダメージを通知する
    readonly Subject<IReadOnlyList<AbilityHitTargetDamage>> _onMotionFinished = new();
    public Observable<IReadOnlyList<AbilityHitTargetDamage>> OnMotionFinished => _onMotionFinished;

    // 終了時の合計ダメージを表示すべきときに、対象ごとの合計を通知する(DamagePopup_ParentViewが購読)。
    // 合わせたヒット数が2以上のときだけ流す(単発は合計を出さない)。追撃する1回目は流さずに持ち越し、
    // 追撃の2回目の終わりに両方を足した合計を流す。2回目を撃たなかったときはReleaseHeldTotalDamageで1回目の合計を流す
    readonly Subject<IReadOnlyList<AbilityHitTargetDamage>> _onTotalDamage = new();
    public Observable<IReadOnlyList<AbilityHitTargetDamage>> OnTotalDamage => _onTotalDamage;

    // 要求の追加効果(AdditionalEffect)が発動した直後に1回流す。追加効果の無い要求・発動前に捨てられた追加効果では流れない。
    // 再生終了時に発動する場合も、OnMotionFinishedより先に流れる(HpStopperManagerがこれを受けて解除条件をもう一度評価し、
    // BattleLoopが終了を待ってから解除を確定させるまでに済ませるため)
    readonly Subject<Unit> _onAdditionalEffectApplied = new();
    public Observable<Unit> OnAdditionalEffectApplied => _onAdditionalEffectApplied;

    readonly Queue<AbilityHit> _pendingHits = new();
    Action _pendingAdditionalEffect; // まだ発動していない追加効果(D-168)。発動したら、または次のRequestMotionで捨てたらnull
    readonly Dictionary<CharacterStatus, int> _totalDamageByTarget = new(); // 対象ごとの累積ダメージ(RequestMotion時にクリア。追撃の2回目ではクリアせず足し続ける)
    int _totalHitCount; // 合計ダメージに含めるヒット数(要求のヒット数の和)。2以上のときだけ合計を出す
    bool _holdsTotalDamage; // 直近の要求が合計ダメージを持ち越すか(追撃する1回目)
    bool _isHoldingTotalDamage; // 持ち越した合計ダメージをまだ流していないか

    // 直近の要求で、弱点を突いたヒットをHPへ反映したか(D-225)。BattleLoopが自分の技のモーション終了直後に読んで追加ターンを判定する。
    // 最後に出した要求のぶんだけで、RequestMotionのたびに下ろす(トラップ・反撃・誘発の要求も同じ窓口を通るため、読むタイミングに注意)
    public bool HasHitWeakness { get; private set; }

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
        if (_pendingAdditionalEffect != null)
        {
            Debug.LogWarning($"{nameof(AbilityMotionState)}: {nameof(RequestMotion)}の時点で前回モーションの追加効果がまだ発動していません。NotifyMotionFinishedを経ずに次のRequestMotionが呼ばれた可能性があります。前回の追加効果は捨てます。");
        }
        _pendingAdditionalEffect = request.AdditionalEffect;
        foreach (var hit in request.Hits)
        {
            _pendingHits.Enqueue(hit);
        }
        // 追撃の2回目は、持ち越した1回目の合計に足し続ける。それ以外の要求では合計を始め直す
        if (!(request.ContinuesTotalDamage && _isHoldingTotalDamage))
        {
            if (_isHoldingTotalDamage)
            {
                Debug.LogWarning($"{nameof(AbilityMotionState)}: 持ち越した合計ダメージを流さないまま次の{nameof(RequestMotion)}が呼ばれました。持ち越した合計は捨てます。");
            }
            _totalDamageByTarget.Clear();
            _totalHitCount = 0;
        }
        _totalHitCount += request.Hits.Count;
        _holdsTotalDamage = request.HoldsTotalDamage;
        _isHoldingTotalDamage = false;
        HasHitWeakness = false;
        _onMotionRequested.OnNext(request);
    }

    // モーション再生View側が1ヒットのAnimationEventで呼ぶ。このタイミングで初めて対象のHPへダメージ(回復ヒットなら回復)を反映する。
    // 回復は終了時の合計ダメージに載せない(OnMotionFinishedの内訳はダメージだけ)。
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
            if (targetDamage.IsHeal)
            {
                targetDamage.Target.ApplyHeal(targetDamage.Damage);
                continue;
            }

            targetDamage.Target.ApplyDamage(targetDamage.Damage);
            if (targetDamage.IsWeakness) HasHitWeakness = true;
            _totalDamageByTarget[targetDamage.Target] = _totalDamageByTarget.GetValueOrDefault(targetDamage.Target) + targetDamage.Damage;
            targetDamage.OnLanded?.Invoke();
        }
        _onHit.OnNext(hit.TargetDamages);
    }

    // モーション再生View側が追加効果のAnimationEvent(OnApplyAdditionalEffect)で呼ぶ。追加効果を1回だけ発動する(D-168)。
    // 発動するものが無い(追加効果の無いアビリティ・発動済み・要求の前)ときは警告を出して何もしない
    public void NotifyAdditionalEffect()
    {
        if (_pendingAdditionalEffect == null)
        {
            Debug.LogWarning($"{nameof(AbilityMotionState)}: {nameof(NotifyAdditionalEffect)}が呼ばれましたが、発動する追加効果がありません(発動済み、または追加効果の無いアビリティ)。AnimationClip上のOnApplyAdditionalEffectイベントを確認してください。");
            return;
        }
        ApplyPendingAdditionalEffect();
    }

    void ApplyPendingAdditionalEffect()
    {
        var effect = _pendingAdditionalEffect;
        _pendingAdditionalEffect = null;
        if (effect == null) return;
        effect.Invoke();
        _onAdditionalEffectApplied.OnNext(Unit.Default);
    }

    // モーション再生View側が再生終了のAnimationEventで呼ぶ。
    // 追加効果がまだ発動していなければ(クリップにOnApplyAdditionalEffectが無い)、終了を流す前にここで発動する(D-168)。
    // AnimationClip上のOnHitイベント数がAttackCountに満たない場合、未消化のヒットが残ったままになり
    // 該当分のダメージがHPへ反映されずに消えるため警告を出す
    public void NotifyMotionFinished()
    {
        if (_pendingHits.Count > 0)
        {
            Debug.LogWarning($"{nameof(AbilityMotionState)}: {nameof(NotifyMotionFinished)}の時点で未消化のヒットが{_pendingHits.Count}件残っています。AnimationClip上のOnHitイベント数がAttackCountに満たず、ダメージが反映されていません。");
        }
        ApplyPendingAdditionalEffect();
        var totals = CreateTotals();
        // 合計ダメージの表示は終了の通知より先に流す(BattleLoopが終了の直後に「合計ダメージが表示中か」を見るため)
        if (_holdsTotalDamage) _isHoldingTotalDamage = true;
        else EmitTotalDamage(totals);
        _onMotionFinished.OnNext(totals);
    }

    // 追撃の2回目を撃たなかったとき、BattleLoopが呼ぶ。持ち越した1回目の合計ダメージをここで流す。持ち越していなければ何もしない
    public void ReleaseHeldTotalDamage()
    {
        if (!_isHoldingTotalDamage) return;
        _isHoldingTotalDamage = false;
        EmitTotalDamage(CreateTotals());
    }

    List<AbilityHitTargetDamage> CreateTotals() =>
        _totalDamageByTarget.Select(kv => new AbilityHitTargetDamage(kv.Key, kv.Value)).ToList();

    void EmitTotalDamage(IReadOnlyList<AbilityHitTargetDamage> totals)
    {
        if (_totalHitCount < 2) return; // 単発は終了時合計を表示しない
        _onTotalDamage.OnNext(totals);
    }
}

// モーション再生に必要な最小情報。Attribute/AttackTypeはHPストッパーの解除条件判定(HpStopperManager)が使う
public readonly struct AbilityMotionRequest
{
    public readonly string ActorId;
    public readonly string AbilityName;
    public readonly string MotionStateName;
    public readonly IReadOnlyList<AbilityHit> Hits;
    public readonly AttributeType Attribute;
    public readonly AttackType AttackType;
    // 狙う相手。Viewが行為者の向き直りと移動先に使う(D-148)。選択された対象があればそれ、無ければ対象の先頭。対象が無ければnull
    public readonly CharacterStatus FocusTarget;
    // トラップの演出のプレハブ。トラップの要求ではMotionStateNameが空で、Viewは行為者のモーションの代わりにこれを対象の位置に出す(D-159)。
    // アビリティの要求ではnull
    public readonly GameObject EffectPrefab;
    // まだ発動していないアビリティの追加効果(D-168)。AbilityMotionStateがNotifyAdditionalEffect、無ければ再生終了時に1回だけ呼ぶ。無ければnull
    public readonly Action AdditionalEffect;
    // かばう組(D-189)。かばったときだけ入り、Viewがかばうキャラの移動と受けの構えに使う。かばっていなければnull
    public readonly AbilityCover Cover;
    // 終了時の合計ダメージを出さずに持ち越すか(追撃する1回目)。持ち越した合計は追撃の2回目の合計に足される
    public readonly bool HoldsTotalDamage;
    // 持ち越した合計ダメージに足し続けるか(追撃の2回目)
    public readonly bool ContinuesTotalDamage;

    public AbilityMotionRequest(string actorId, string abilityName, string motionStateName, IReadOnlyList<AbilityHit> hits, AttributeType attribute, AttackType attackType, CharacterStatus focusTarget = null, GameObject effectPrefab = null, Action additionalEffect = null, AbilityCover cover = null,
        bool holdsTotalDamage = false, bool continuesTotalDamage = false)
    {
        HoldsTotalDamage = holdsTotalDamage;
        ContinuesTotalDamage = continuesTotalDamage;
        AdditionalEffect = additionalEffect;
        Cover = cover;
        ActorId = actorId;
        AbilityName = abilityName;
        MotionStateName = motionStateName;
        Hits = hits;
        Attribute = attribute;
        AttackType = attackType;
        FocusTarget = focusTarget;
        EffectPrefab = effectPrefab;
    }
}

// かばう組(D-189)。ヒット内訳の対象はすでにCovererへすり替わっていて(D-188)、
// Coveredは、かばうキャラを立たせる位置(かばわれた味方の前)を決めるためだけに使う
public class AbilityCover
{
    public CharacterStatus Coverer { get; }  // かばうキャラ(騎士)
    public CharacterStatus Covered { get; }  // かばわれた味方(敵が最初に狙った相手)

    public AbilityCover(CharacterStatus coverer, CharacterStatus covered)
    {
        Coverer = coverer;
        Covered = covered;
    }
}

// 1ヒット分の情報。NotifyHit呼び出し時にTargetDamagesの内容をまとめてHPへ反映し、
// そのままOnHitで通知する
public readonly struct AbilityHit
{
    public readonly IReadOnlyList<AbilityHitTargetDamage> TargetDamages;

    public AbilityHit(IReadOnlyList<AbilityHitTargetDamage> targetDamages)
    {
        TargetDamages = targetDamages;
    }
}

// 1ヒットにおける、1対象あたりのダメージ量。IsHealがtrueのときは回復量(Damageに入れる)
public readonly struct AbilityHitTargetDamage
{
    public readonly CharacterStatus Target;
    public readonly int Damage;
    public readonly bool IsHeal; // trueならDamageは回復量。NotifyHitでダメージではなくHPの回復として反映する
    // このダメージがHPへ反映された直後に呼ぶ。このヒットで使う、1ヒットで解除される軽減(気合)を外す(D-196)。無ければnull
    public readonly Action OnLanded;
    // このヒットがクリティカルか(D-212)。ダメージには倍率を掛けた後の値が入っている。表示(OnHit)が専用のポップアップを選ぶのに使う(D-219)
    public readonly bool IsCritical;
    // このヒットが対象の属性弱点を突いたか(D-225)。技を選んだ時点の耐性で決めた印。表示(OnHit)が弱点用のポップアップを選ぶのと、
    // AbilityMotionState.HasHitWeaknessに使う。回復・味方への技・トラップ・反撃のヒットには付かない
    public readonly bool IsWeakness;

    public AbilityHitTargetDamage(CharacterStatus target, int damage, bool isHeal = false, Action onLanded = null, bool isCritical = false, bool isWeakness = false)
    {
        IsWeakness = isWeakness;
        IsCritical = isCritical;
        Target = target;
        Damage = damage;
        IsHeal = isHeal;
        OnLanded = onLanded;
    }
}
