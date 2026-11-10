using System.Collections.Generic;
using NUnit.Framework;

// IAbilityContext.PredictTarget(敵AIの予測用に、技が付けるデバフを付けた後の対象を返す)の検証(ticket-395)。
// 根拠: Spec-Documents システム/アビリティ実行.md 登場クラス IAbilityContext/AbilityContext(PredictTarget。守備力・耐性を持つ対象の写しと、被ダメージの倍率を返す。
//       既定の実装は付けない(今の状態のまま))、システム/状態効果/README.md 登場クラス AbilityContext(CreatePreview の写しで求めて返す)、
//       設計判断/アビリティ実行.md D-269(本物の状態は変えない)
// 設計書から決めきれず、こう仮定した点:
// - シグネチャは IAbilityContext の既定実装つきメンバ
//     PredictedTarget PredictTarget(AbilityDataAsset ability, CharacterStatus target, bool includeOneHit)
//   includeOneHit は GetDamageTakenMultiplier と同じ意味(false なら最初の1ヒットで解除される軽減を含めない)。
//   PredictDamagePerHit が false、PredictTotalDamage の1ヒット目が true で呼ぶ想定
// - 戻り値 PredictedTarget は、対象の写し Target(CharacterStatus)と被ダメージの倍率 DamageTakenMultiplier(float)を持つ
// - 既定の実装は、渡された target の今の状態と GetDamageTakenMultiplier(target.Id, includeOneHit) を返す
// - RandomOpponent の技でデバフを含めない扱いを、PredictTarget と AbilityExecutor のどちらが受け持つかは決めきれないので、ここでは検証しない
//   (AbilityExecutor_PredictTriggeredDebuff_Test で予測と実際の一致として検証する)
public class AbilityContext_PredictTarget_Test
{
    TriggeredDebuffBattleFixture _f;
    TriggeredDebuffBattleFixture _twin; // 比較相手(デバフを手で付けた対象)を作る、同じ前提の対戦
    HyoizanDebuffTestAssets _hyoizan;
    CharacterStatus _enemy;  // 予測する側(使用者)
    CharacterStatus _target; // デバフを付けられる側

    [SetUp]
    public void SetUp()
    {
        _f = TriggeredDebuffBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _twin = TriggeredDebuffBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _hyoizan = new HyoizanDebuffTestAssets();
        _enemy = _f.Enemies[0];
        _target = _f.Players[0];
    }

    [TearDown]
    public void TearDown()
    {
        _hyoizan.Dispose();
        _twin.Dispose();
        _f.Dispose();
    }

    PredictedTarget Predict(AbilityDataAsset ability, bool includeOneHit = false) =>
        _f.CreateContext(_enemy).PredictTarget(ability, _target, includeOneHit);

    // ---- AbilityContext(本物の状態から写しを作る) ----

    // 返す対象は本物の対象とは別のインスタンス(写し)
    [Test]
    public void PredictTarget_本物とは別の対象の写しを返す()
    {
        var predicted = Predict(_f.CreateAttack(debuffs: _f.CreateDefenseDown()));

        Assert.AreNotSame(_target, predicted.Target);
    }

    // 守備力ダウンを付ける技では、写しの守備力が、同じデバフを手で付けた対象の守備力と同じになる
    [Test]
    public void PredictTarget_守備力ダウンを付けた後の守備力を返す()
    {
        var debuff = _f.CreateDefenseDown();
        _twin.Give(_twin.Players[0], debuff, _twin.Enemies[0]);

        var predicted = Predict(_f.CreateAttack(debuffs: debuff));

        Assert.AreEqual(_twin.Players[0].Defense, predicted.Target.Defense, 1e-5f);
    }

    // 濡鳥の怨念を付ける技では、写しの水耐性が、同じデバフを手で付けた対象の水耐性と同じになる(耐性0の対象なら弱点になる)
    [Test]
    public void PredictTarget_耐性ダウンを付けた後の耐性を返す()
    {
        var nureba = _hyoizan.CreateNureba();
        _twin.Give(_twin.Players[0], nureba, _twin.Enemies[0]);

        var predicted = Predict(_f.CreateAttack(attribute: AttributeType.Water, debuffs: nureba));

        Assert.AreEqual(_twin.Players[0].GetAttributeResistance(AttributeType.Water), predicted.Target.GetAttributeResistance(AttributeType.Water), 1e-5f);
    }

    // 青龍の威圧を付ける技では、被ダメージの倍率が、同じデバフを手で付けた対象の倍率と同じになる
    [Test]
    public void PredictTarget_被ダメージを増やすデバフを付けた後の倍率を返す()
    {
        var seiryu = _hyoizan.CreateSeiryu();
        _twin.Give(_twin.Players[0], seiryu, _twin.Enemies[0]);

        var predicted = Predict(_f.CreateAttack(debuffs: seiryu));

        Assert.AreEqual(_twin.Manager.GetDamageTakenMultiplier(_twin.Players[0].Id, includeOneHit: false), predicted.DamageTakenMultiplier, 1e-5f);
    }

    // デバフを持たない技では、写しの守備力・倍率は今の状態のまま
    [Test]
    public void PredictTarget_デバフを持たない技では今の守備力のまま()
    {
        var predicted = Predict(_f.CreateAttack());

        Assert.AreEqual(_target.Defense, predicted.Target.Defense, 1e-5f);
    }

    // includeOneHit が false なら、対象が持つ気合(1ヒットで解除される軽減)を倍率に含めない
    [Test]
    public void PredictTarget_includeOneHitがfalseなら気合を倍率に含めない()
    {
        _f.Give(_target, _f.Base.CreateFocus());

        var predicted = Predict(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), includeOneHit: false);

        Assert.AreEqual(_f.Manager.GetDamageTakenMultiplier(_target.Id, includeOneHit: false), predicted.DamageTakenMultiplier, 1e-5f);
    }

    // includeOneHit が true なら、対象が持つ気合を倍率に含める
    [Test]
    public void PredictTarget_includeOneHitがtrueなら気合を倍率に含める()
    {
        _f.Give(_target, _f.Base.CreateFocus());

        var predicted = Predict(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), includeOneHit: true);

        Assert.AreEqual(_f.Manager.GetDamageTakenMultiplier(_target.Id, includeOneHit: true), predicted.DamageTakenMultiplier, 1e-5f);
    }

    // 写しを返しても、本物の対象の守備力は変わらない
    [Test]
    public void PredictTarget_本物の対象の守備力を変えない()
    {
        var before = _target.Defense;

        Predict(_f.CreateAttack(debuffs: _f.CreateDefenseDown()));

        Assert.AreEqual(before, _target.Defense);
    }

    // 写しを返しても、本物の対象にデバフは付かない
    [Test]
    public void PredictTarget_本物の対象にデバフを付けない()
    {
        var debuff = _f.CreateDefenseDown();

        Predict(_f.CreateAttack(debuffs: debuff));

        Assert.IsFalse(_f.Has(_target, debuff));
    }

    // ---- 既定の実装(テストの偽物など、PredictTarget を実装しない IAbilityContext) ----

    // 既定の実装はデバフを付けず、対象の今の守備力のまま返す
    [Test]
    public void PredictTarget_既定の実装はデバフを付けず今の守備力のまま()
    {
        IAbilityContext context = new MinimalAbilityContext();

        var predicted = context.PredictTarget(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), _target, includeOneHit: false);

        Assert.AreEqual(_target.Defense, predicted.Target.Defense, 1e-5f);
    }

    // 既定の実装の被ダメージの倍率は、GetDamageTakenMultiplier の値(既定なら軽減なし)のまま
    [Test]
    public void PredictTarget_既定の実装の倍率はGetDamageTakenMultiplierのまま()
    {
        IAbilityContext context = new MinimalAbilityContext();

        var predicted = context.PredictTarget(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), _target, includeOneHit: false);

        Assert.AreEqual(context.GetDamageTakenMultiplier(_target.Id, includeOneHit: false), predicted.DamageTakenMultiplier, 1e-5f);
    }

    // 必須のメンバだけを実装した IAbilityContext(既定の実装を確かめるため、PredictTarget は実装しない)
    class MinimalAbilityContext : IAbilityContext
    {
        public ICharacterBuffState Self { get; } = new ActivationConditionTestHelper.FakeBuffState();
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();
        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 100;
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
