using System.Text.RegularExpressions;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;

// AbilityMotionStateが、追加効果(AbilityMotionRequest.AdditionalEffect)の発動直後に OnAdditionalEffectApplied を1回だけ流すことを検証する。
// 根拠: Notionチケット#412 本文「検証フィードバックによる仕様の追加(2026-11-28)」
//       (追加効果が発動したことはAbilityMotionStateが新しく通知する。追加効果が発動した直後に1回流れ、追加効果が無ければ流れない)
// 前提(チケット本文の予定の名前): Observable<Unit> AbilityMotionState.OnAdditionalEffectApplied
// 追加効果の発動タイミング自体(NotifyAdditionalEffect、無ければ再生終了時に1回だけ。D-168)は既存の AbilityExecutor_AdditionalEffectTiming_Test が見ている
public class AbilityMotionState_AdditionalEffectApplied_Test
{
    AbilityMotionState _state;
    int _appliedCount;
    int _noticeCount;

    [SetUp]
    public void SetUp()
    {
        _state = new AbilityMotionState();
        _appliedCount = 0;
        _noticeCount = 0;
    }

    // ---- 追加効果がある要求 ----

    // NotifyAdditionalEffectで追加効果が発動すると、通知が1回流れる
    [Test]
    public void NotifyAdditionalEffect_で追加効果が発動すると通知が1回流れる()
    {
        _state.RequestMotion(CreateRequest(withAdditionalEffect: true));
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        _state.NotifyAdditionalEffect();

        Assert.AreEqual(1, _noticeCount);
    }

    // 通知は追加効果が発動した「後」に流れる: 通知を受けた時点で、追加効果はもう発動している
    [Test]
    public void 通知を受けた時点で追加効果は発動済み()
    {
        _state.RequestMotion(CreateRequest(withAdditionalEffect: true));
        var appliedCountAtNotice = -1;
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => appliedCountAtNotice = _appliedCount);

        _state.NotifyAdditionalEffect();

        Assert.AreEqual(1, appliedCountAtNotice);
    }

    // 要求とヒットの通知だけでは(まだ追加効果が発動していないので)通知は流れない
    [Test]
    public void 追加効果が発動する前は通知が流れない()
    {
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        _state.RequestMotion(CreateRequest(withAdditionalEffect: true));
        _state.NotifyHit();

        Assert.AreEqual(0, _noticeCount);
    }

    // NotifyAdditionalEffectで発動した後に再生が終わっても、通知は2回目を流さない(追加効果は1回だけ発動するため)
    [Test]
    public void NotifyAdditionalEffect_の後に再生が終わっても通知は1回だけ()
    {
        _state.RequestMotion(CreateRequest(withAdditionalEffect: true));
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        _state.NotifyAdditionalEffect();
        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, _noticeCount);
    }

    // クリップに追加効果のイベントが無く、再生終了時に追加効果が発動したときも、通知が1回流れる
    [Test]
    public void 再生終了時に追加効果が発動したときも通知が1回流れる()
    {
        _state.RequestMotion(CreateRequest(withAdditionalEffect: true));
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, _noticeCount);
    }

    // 再生終了時に発動したときも、通知を受けた時点で追加効果はもう発動している
    [Test]
    public void 再生終了時の発動でも通知を受けた時点で追加効果は発動済み()
    {
        _state.RequestMotion(CreateRequest(withAdditionalEffect: true));
        var appliedCountAtNotice = -1;
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => appliedCountAtNotice = _appliedCount);

        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, appliedCountAtNotice);
    }

    // 追加効果のある要求が2回続けば、それぞれの発動で1回ずつ、合わせて2回流れる
    [Test]
    public void 追加効果のある要求が2回続けば通知も2回流れる()
    {
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        PlayToEnd(CreateRequest(withAdditionalEffect: true));
        PlayToEnd(CreateRequest(withAdditionalEffect: true));

        Assert.AreEqual(2, _noticeCount);
    }

    // 発動しないまま次の要求で捨てられた追加効果については、通知は流れない(発動していないため)
    [Test]
    public void 発動しないまま捨てられた追加効果では通知が流れない()
    {
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);
        _state.RequestMotion(CreateRequest(withAdditionalEffect: true));

        // 前回の追加効果が未発動・未消化のヒットが残っている警告が出る(どちらも想定内)
        LogAssert.Expect(LogType.Warning, new Regex(".+"));
        LogAssert.Expect(LogType.Warning, new Regex(".+"));
        _state.RequestMotion(CreateRequest(withAdditionalEffect: false));

        Assert.AreEqual(0, _noticeCount);
    }

    // ---- 追加効果が無い要求 ----

    // 追加効果の無い要求では、再生が終わっても通知は流れない
    [Test]
    public void 追加効果の無い要求では再生が終わっても通知が流れない()
    {
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        PlayToEnd(CreateRequest(withAdditionalEffect: false));

        Assert.AreEqual(0, _noticeCount);
    }

    // 追加効果の無い要求でNotifyAdditionalEffectが呼ばれても(クリップのイベントの置き間違い)、通知は流れない
    [Test]
    public void 追加効果の無い要求でNotifyAdditionalEffectが呼ばれても通知が流れない()
    {
        _state.RequestMotion(CreateRequest(withAdditionalEffect: false));
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        LogAssert.Expect(LogType.Warning, new Regex(".+"));
        _state.NotifyAdditionalEffect();

        Assert.AreEqual(0, _noticeCount);
    }

    // 追加効果のある要求の後に追加効果の無い要求が来ても、後の要求では通知が流れない(前の要求の分は前の要求で1回だけ)
    [Test]
    public void 追加効果のある要求の後の追加効果の無い要求では通知が流れない()
    {
        PlayToEnd(CreateRequest(withAdditionalEffect: true));
        using var subscription = _state.OnAdditionalEffectApplied.Subscribe(_ => _noticeCount++);

        PlayToEnd(CreateRequest(withAdditionalEffect: false));

        Assert.AreEqual(0, _noticeCount);
    }

    // ---- helpers ----

    void PlayToEnd(AbilityMotionRequest request)
    {
        _state.RequestMotion(request);
        foreach (var _ in request.Hits) _state.NotifyHit();
        _state.NotifyMotionFinished();
    }

    // 1ヒットの攻撃の要求。withAdditionalEffectなら、発動回数を数える追加効果を持たせる
    AbilityMotionRequest CreateRequest(bool withAdditionalEffect)
    {
        var target = new CharacterStatus("target", "target", null, CharacterTeam.Enemy, speed: 10f, attack: 10f, defense: 0f, maxHp: 1000);
        var hits = new[] { new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) }) };
        return new AbilityMotionRequest("actor", "ability", "motion", hits, AttributeType.None, AttackType.Melee,
            additionalEffect: withAdditionalEffect ? () => _appliedCount++ : null);
    }
}
