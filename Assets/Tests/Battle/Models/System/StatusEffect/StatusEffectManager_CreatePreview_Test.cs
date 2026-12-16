using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 予測用の StatusEffectManager(CreatePreview)が、対象の写しと効果一覧の写しだけを持ち、本物の付与処理(TryApply)の規則をそのまま通しつつ、
// 本物の状態(効果一覧・CharacterStatus)を変えず、持続ターンを消化せず、通知も届けないことの検証(ticket-395)。
// 根拠: Spec-Documents システム/状態効果/README.md 登場クラス StatusEffectManager(CreatePreview。持続ターンを消化せず、通知も誰にも届かない)、
//       設計判断/アビリティ実行.md D-269(写しへ本物の TryApply で付ければ、断る・同名の上書き・枠あふれの追い出し・相互排他の規則も OnApplied の中身もそのまま通る。本物の状態は変えない)
// 設計書から決めきれず、こう仮定した点:
// - シグネチャは public StatusEffectManager CreatePreview(CharacterStatus previewTarget)(本物のインスタンスメソッド)。
//   previewTarget は CharacterStatus.CreatePreviewCopy で作った対象の写しで、本物の対象と同じ Id を持つ。
//   写しの StatusEffectManager は、その Id の効果一覧の写しを持ち、OnApplied/OnRemoved の対象として previewTarget を渡す
// - 写しの効果一覧の各要素(ActiveStatusEffect)は、本物と同じアセット・残りターンを持つ
public class StatusEffectManager_CreatePreview_Test
{
    TriggeredDebuffBattleFixture _f;
    HyoizanDebuffTestAssets _hyoizan;
    CharacterStatus _target; // 本物の対象
    CharacterStatus _giver;  // 付与者

    [SetUp]
    public void SetUp()
    {
        _f = TriggeredDebuffBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _hyoizan = new HyoizanDebuffTestAssets();
        _target = _f.Enemies[0];
        _giver = _f.Players[0];
    }

    [TearDown]
    public void TearDown()
    {
        _hyoizan.Dispose();
        _f.Dispose();
    }

    (StatusEffectManager preview, CharacterStatus copy) CreatePreview()
    {
        var copy = _target.CreatePreviewCopy();
        return (_f.Manager.CreatePreview(copy), copy);
    }

    // ---- 写しの中身 ----

    // 写しは、本物の対象が持っている効果を同じ順で持つ
    [Test]
    public void CreatePreview_本物の対象の効果一覧を写す()
    {
        var first = _f.CreateDefenseDown("守備力ダウン");
        var second = _hyoizan.CreateNureba();
        _f.Give(_target, first, _giver);
        _f.Give(_target, second, _giver);

        var (preview, copy) = CreatePreview();

        CollectionAssert.AreEqual(new StatusEffectDataAsset[] { first, second }, preview.GetActiveEffects(copy.Id).Select(e => e.Asset).ToArray());
    }

    // 写しの効果は、本物の効果の残りターンを引き継ぐ
    [Test]
    public void CreatePreview_効果の残りターンを写す()
    {
        _f.Give(_target, _f.CreateDefenseDown(duration: 3), _giver);
        _f.Manager.GetActiveEffects(_target.Id)[0].RemainingTurns = 1;

        var (preview, copy) = CreatePreview();

        Assert.AreEqual(1, preview.GetActiveEffects(copy.Id)[0].RemainingTurns);
    }

    // 写しの被ダメージの倍率は、本物の対象が持つ効果の倍率と同じ
    [Test]
    public void CreatePreview_被ダメージの倍率が本物と同じ()
    {
        _f.Give(_target, _hyoizan.CreateSeiryu(), _giver);

        var (preview, copy) = CreatePreview();

        Assert.AreEqual(_f.Manager.GetDamageTakenMultiplier(_target.Id, includeOneHit: true), preview.GetDamageTakenMultiplier(copy.Id, includeOneHit: true), 1e-5f);
    }

    // ---- 写しへの付与は本物の規則を通す ----

    // 写しへ付けたデバフの OnApplied は、本物の対象ではなく対象の写しに効く(写しの守備力が下がる)
    [Test]
    public void TryApply_写しへの付与は対象の写しの守備力を下げる()
    {
        var debuff = _f.CreateDefenseDown();
        var (preview, copy) = CreatePreview();
        var before = copy.Defense;

        preview.TryApply(copy.Id, debuff, _giver);

        Assert.AreEqual(before - debuff.Amount, copy.Defense, 1e-5f);
    }

    // 聖なる護りを持つ対象の写しへは、デバフを付けられない(断る規則を通す)
    [Test]
    public void TryApply_付与を断る効果を持つ対象の写しにはデバフが付かない()
    {
        _f.Give(_target, _f.Base.CreateHolyProtection());
        var (preview, copy) = CreatePreview();

        Assert.IsFalse(preview.TryApply(copy.Id, _f.CreateDefenseDown(), _giver));
    }

    // 同じデバフを持つ対象の写しへ付け直すと、同名の上書きになり守備力ダウンは二重にかからない
    [Test]
    public void TryApply_同名のデバフは写しでも上書きになり二重にかからない()
    {
        var debuff = _f.CreateDefenseDown();
        _f.Give(_target, debuff, _giver);
        var (preview, copy) = CreatePreview();
        var before = copy.Defense;

        preview.TryApply(copy.Id, debuff, _giver);

        Assert.AreEqual(before, copy.Defense, 1e-5f);
    }

    // 相互排他: 青龍の威圧を持つ対象の写しへ濡鳥の怨念を付けると、写しから青龍の威圧が消える
    [Test]
    public void TryApply_相互排他で写しの競合デバフが消える()
    {
        var (nureba, seiryu) = _hyoizan.CreatePair();
        _f.Give(_target, seiryu, _giver);
        var (preview, copy) = CreatePreview();

        preview.TryApply(copy.Id, nureba, _giver);

        Assert.IsFalse(preview.GetActiveEffects(copy.Id).Any(e => e.Asset == seiryu));
    }

    // 相互排他で写しから消えた青龍の威圧の解除(OnRemoved)は写しに効き、写しの風耐性が付ける前(0)に戻る
    [Test]
    public void TryApply_相互排他で消えた競合デバフの分だけ写しの耐性が戻る()
    {
        var (nureba, seiryu) = _hyoizan.CreatePair();
        _f.Give(_target, seiryu, _giver);
        var (preview, copy) = CreatePreview();
        const float windBeforeSeiryu = 0f; // フィクスチャの耐性は全属性0から始まる

        preview.TryApply(copy.Id, nureba, _giver);

        Assert.AreEqual(windBeforeSeiryu, copy.GetAttributeResistance(AttributeType.Wind), 1e-5f);
    }

    // 枠あふれ: 満杯の対象の写しへ無枠のデバフを付けると、写しの一番新しい無枠の効果(気合)が追い出される
    [Test]
    public void TryApply_枠あふれで写しの気合が追い出される()
    {
        var focus = FillWithFocus();
        var (preview, copy) = CreatePreview();

        preview.TryApply(copy.Id, _f.Base.CreateDebuff("目印のデバフ", EffectFrame.None), _giver);

        Assert.IsFalse(preview.GetActiveEffects(copy.Id).Any(e => e.Asset == focus));
    }

    // ---- 本物の状態を変えない ----

    // 写しへ付けても、本物の対象の効果一覧には増えない
    [Test]
    public void TryApply_写しへの付与は本物の効果一覧を変えない()
    {
        var debuff = _f.CreateDefenseDown();
        var (preview, copy) = CreatePreview();

        preview.TryApply(copy.Id, debuff, _giver);

        Assert.IsFalse(_f.Has(_target, debuff));
    }

    // 写しへ付けても、本物の対象の守備力は変わらない
    [Test]
    public void TryApply_写しへの付与は本物の対象の守備力を変えない()
    {
        var before = _target.Defense;
        var (preview, copy) = CreatePreview();

        preview.TryApply(copy.Id, _f.CreateDefenseDown(), _giver);

        Assert.AreEqual(before, _target.Defense);
    }

    // 相互排他で写しから消えた競合デバフ(青龍の威圧)は、本物からは消えない
    [Test]
    public void TryApply_相互排他で写しから消えても本物の競合デバフは残る()
    {
        var (nureba, seiryu) = _hyoizan.CreatePair();
        _f.Give(_target, seiryu, _giver);
        var (preview, copy) = CreatePreview();

        preview.TryApply(copy.Id, nureba, _giver);

        Assert.IsTrue(_f.Has(_target, seiryu));
    }

    // 相互排他で写しの競合デバフが消えても、本物の風耐性は下がったまま(本物の対象に OnRemoved が効かない)
    [Test]
    public void TryApply_相互排他で写しから消えても本物の耐性は変わらない()
    {
        var (nureba, seiryu) = _hyoizan.CreatePair();
        _f.Give(_target, seiryu, _giver);
        var windBefore = _target.GetAttributeResistance(AttributeType.Wind);
        var (preview, copy) = CreatePreview();

        preview.TryApply(copy.Id, nureba, _giver);

        Assert.AreEqual(windBefore, _target.GetAttributeResistance(AttributeType.Wind), 1e-5f);
    }

    // 枠あふれで写しから追い出された気合は、本物からは消えない
    [Test]
    public void TryApply_枠あふれで写しから追い出されても本物の気合は残る()
    {
        var focus = FillWithFocus();
        var (preview, copy) = CreatePreview();

        preview.TryApply(copy.Id, _f.Base.CreateDebuff("目印のデバフ", EffectFrame.None), _giver);

        Assert.IsTrue(_f.Has(_target, focus));
    }

    // 写しへの付与で、本物の効果一覧の変更通知(EffectsChanged)は流れない
    [Test]
    public void TryApply_写しへの付与で本物の変更通知は流れない()
    {
        var (preview, copy) = CreatePreview();
        var notified = new List<string>();
        using var subscription = _f.Manager.EffectsChanged.Subscribe(notified.Add);

        preview.TryApply(copy.Id, _f.CreateDefenseDown(), _giver);

        CollectionAssert.IsEmpty(notified);
    }

    // ---- 持続ターン ----

    // 写しを作っても、本物の効果の残りターンは手番の終わりに従来どおり1減る(写しが本物の効果を取り込んで止めない)
    [Test]
    public void CreatePreview_写しを作っても本物の残りターンは手番の終わりに減る()
    {
        _f.Give(_target, _f.CreateDefenseDown(duration: 3), _giver);
        var before = _f.Manager.GetActiveEffects(_target.Id)[0].RemainingTurns;
        CreatePreview();

        _f.Base.TurnManager.EndTurn(_target);

        Assert.AreEqual(before - 1, _f.Manager.GetActiveEffects(_target.Id)[0].RemainingTurns);
    }

    // 本物の対象に、9つの銀枠の埋め草と一番新しい無枠の気合を付けて10枠を満杯にし、気合を返す
    DamageReductionBuffDataAsset FillWithFocus()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount - 1; i++)
        {
            _f.Give(_target, _f.Base.CreateBuff($"埋め草{i}", frame: EffectFrame.Silver));
        }
        var focus = _f.Base.CreateReductionBuff("気合", 0.3f, true, 3);
        focus.Frame = EffectFrame.None;
        _f.Give(_target, focus);
        Assert.AreEqual(StatusEffectManager.MaxSlotCount, _f.Manager.GetActiveEffects(_target.Id).Count, "前提: 枠が満杯のはず");
        return focus;
    }
}
