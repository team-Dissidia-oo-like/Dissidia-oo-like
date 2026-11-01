using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// AbilityExecutor が、攻撃するキャラに付いている効果の与ダメージ倍率(濡鳥の怨念・青龍の威圧)を1発のダメージに掛けることの検証。
// 通常の攻撃(Execute)・反撃(ExecuteCounter)・敵AIの予測(PredictDamagePerHit・PredictTotalDamage)・回復(掛けない)を扱う。
// 根拠: Spec-Documents システム/アビリティ実行.md「与ダメージの倍率」(使用者の与ダメージ倍率を被ダメージ軽減と同じ掛け算で1発に掛ける。技を選んだ時点に計算する。
//       回復量には掛けない。反撃では反撃する側、予測では使う側の倍率)、
//       システム/状態効果/憑依斬のデバフ.md(与ダメージ・被ダメージの倍率は耐性・軽減などと掛け合わせる。耐性0のキャラは水/風が弱点になる)、
//       設計判断/状態効果/個別効果.md D-244・D-245(予測は IAbilityContext.GetDamageDealtMultiplier 経由、既定は1)・D-247
// 設計書から決めきれず、こう仮定した点:
// - IAbilityContext.GetDamageDealtMultiplier のシグネチャは float GetDamageDealtMultiplier(string characterId)(既定実装で1を返す)。
//   AbilityContext は StatusEffectManager.GetDamageDealtMultiplier に委ねる
// - 丸めは従来どおり1発ごとに Math.Round(偶数丸め)。.5 にならない値で組む
// 共通の数値: 使用者の攻撃力100・威力0・対象の守備力0・耐性なし → 倍率なしの1発は100
public class AbilityExecutor_DamageDealtMultiplier_Test
{
    const float UserAttack = 100f;
    const int BaseDamage = 100;
    const int DealtDownDamage = 97; // 100 × 0.97

    ReductionBattleFixture _f;
    HyoizanDebuffTestAssets _assets;
    CharacterStatus _user;    // 攻撃する側(敵0)
    CharacterStatus _target;  // 攻撃される側(味方0)
    CharacterStatus _target2; // 攻撃される側(味方1)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _assets = new HyoizanDebuffTestAssets();
        _user = _f.Enemies[0];
        _target = _f.Players[0];
        _target2 = _f.Players[1];
        _user.Attack = UserAttack;
        _f.AssertParticipants(_user, _target, _target2);
    }

    [TearDown]
    public void TearDown()
    {
        _assets.Dispose();
        _f.Dispose();
    }

    // ---- 通常の攻撃(Execute) ----

    // 倍率を持つ効果が無ければ、従来どおりのダメージ(基準)
    [Test]
    public void Execute_倍率が無ければ従来どおりのダメージ()
    {
        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 使用者に濡鳥の怨念が付いていると、与えるダメージが3%減る(100 → 97)
    [Test]
    public void Execute_使用者に濡鳥の怨念が付いているとダメージが3パーセント減る()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 使用者に青龍の威圧が付いていると、与えるダメージが3%減る(100 → 97。被ダメージ2%増は使用者が受ける側の話で、与ダメージには掛からない)
    [Test]
    public void Execute_使用者に青龍の威圧が付いているとダメージが3パーセント減る()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateSeiryu(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 対象(受ける側)に濡鳥の怨念が付いていても、受けるダメージは変わらない(与ダメージの減少は付けられたキャラが「与える」ダメージにだけ掛かる)
    [Test]
    public void Execute_対象に付いた濡鳥の怨念は受けるダメージを変えない()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 対象に青龍の威圧が付いていると、受けるダメージが2%増える(100 → 102)
    [Test]
    public void Execute_対象に青龍の威圧が付いていると受けるダメージが2パーセント増える()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateSeiryu(), _user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(102, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 使用者の与ダメージ倍率と対象の被ダメージ倍率は掛け合わされる(使用者に濡鳥・対象に青龍: 100 × 0.97 × 1.02 = 98.94 → 99)
    [Test]
    public void Execute_与ダメージ倍率と被ダメージ倍率は掛け合わされる()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);
        _f.Manager.TryApply(_target.Id, _assets.CreateSeiryu(), _user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(99, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 使用者の与ダメージ倍率と対象の被ダメージ軽減は掛け合わされる(反撃の構え5%軽減: 100 × 0.97 × 0.95 = 92.15 → 92)
    [Test]
    public void Execute_与ダメージ倍率と対象の軽減は掛け合わされる()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);
        _f.Manager.TryApply(_target.Id, _f.CreateCounterStance(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(92, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 与ダメージ倍率は守備力との差し引きの後に掛かる(攻撃力150・守備力50 → (150 - 50) × 0.97 = 97)。
    // 攻撃力ダウンで近似した場合(150 × 0.97 - 50 = 95.5)とは違う値になり、相手の守備力によらず「3%」になる(D-244)
    [Test]
    public void Execute_与ダメージ倍率は守備力を差し引いた後に掛かる()
    {
        _user.Attack = 150f;
        _target.Defense = 50f;
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 多段の技では、すべてのヒットに倍率が掛かる(3ヒットとも97。一回きりではない)
    [Test]
    public void Execute_多段の技ではすべてのヒットに倍率が掛かる()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(
            new[] { DealtDownDamage, DealtDownDamage, DealtDownDamage },
            Enumerable.Range(0, 3).Select(i => ReductionBattleFixture.DamageOf(request, i, _target)).ToArray());
    }

    // 全体攻撃では、対象全員に倍率が掛かる
    [Test]
    public void Execute_全体攻撃では対象全員に倍率が掛かる()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.All, 0f), _user, new AbilityMotionState());

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _target), "味方0");
        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _target2), "味方1");
    }

    // 技を撃っても、使用者の濡鳥の怨念は外れない(持続中ずっと効く)
    [Test]
    public void Execute_撃っても与ダメージを下げるデバフは外れない()
    {
        var nureba = _assets.CreateNureba();
        _f.Manager.TryApply(_user.Id, nureba, _target);
        var state = new AbilityMotionState();
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, state, _target);

        state.NotifyHit();

        Assert.IsTrue(_f.Has(_user, nureba));
    }

    // 倍率は技を選んだ時点(Execute)で決まる。ヒットの前にデバフが外れても、HPは倍率を掛けた値だけ減る
    [Test]
    public void NotifyHit_倍率は技を選んだ時点で決まる()
    {
        var nureba = _assets.CreateNureba();
        _f.Manager.TryApply(_user.Id, nureba, _target);
        var state = new AbilityMotionState();
        _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f), _user, state, _target);
        _f.Manager.TryRemoveEffect(_user.Id, nureba);

        state.NotifyHit();

        Assert.AreEqual(ReductionBattleFixture.Hp - DealtDownDamage, _target.CurrentHp.CurrentValue);
    }

    // ---- 耐性ダウンで作られた弱点 ----

    // 濡鳥の怨念が付いた耐性0の対象に水属性で攻撃すると、弱点としてダメージが増える(攻撃力80: 80 × (1 + 0.125) = 90)
    [Test]
    public void Execute_濡鳥の怨念が付いた対象には水属性のダメージが12点5パーセント増える()
    {
        _user.Attack = 80f;
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attribute: AttributeType.Water), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(90, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 濡鳥の怨念が付いた対象への水属性のヒットには、弱点の印が付く
    [Test]
    public void Execute_濡鳥の怨念が付いた対象への水属性のヒットは弱点になる()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attribute: AttributeType.Water), _user, new AbilityMotionState(), _target);

        Assert.IsTrue(request.Hits[0].TargetDamages.Single(d => d.Target == _target).IsWeakness);
    }

    // 青龍の威圧が付いた耐性0の対象に風属性で攻撃すると、耐性ダウンと被ダメージ増加が掛け合わされる(攻撃力80: 80 × 1.25 × 1.02 = 102)
    [Test]
    public void Execute_青龍の威圧が付いた対象への風属性は耐性ダウンと被ダメージ増加が掛け合わされる()
    {
        _user.Attack = 80f;
        _f.Manager.TryApply(_target.Id, _assets.CreateSeiryu(), _user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attribute: AttributeType.Wind), _user, new AbilityMotionState(), _target);

        Assert.AreEqual(102, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // ---- 回復(掛けない) ----

    // 使用者に濡鳥の怨念が付いていても、回復量は減らない(攻撃力60・威力0 → 60のまま)
    [Test]
    public void Execute_回復量には与ダメージ倍率が掛からない()
    {
        var healer = _target;
        healer.Attack = 60f;
        _f.Manager.TryApply(healer.Id, _assets.CreateNureba(), _user);
        var heal = _f.CreateAbility(AbilityTarget.AllAlly, 0f);
        heal.EffectType = AbilityEffectType.Heal;

        var request = _f.Execute(heal, healer, new AbilityMotionState());

        Assert.AreEqual(60, ReductionBattleFixture.DamageOf(request, 0, _target), "使用者本人");
        Assert.AreEqual(60, ReductionBattleFixture.DamageOf(request, 0, _target2), "もう一人の味方");
    }

    // ---- 敵AIの予測 ----

    // 1発の予測に、使用者の与ダメージ倍率が掛かる(97)
    [Test]
    public void PredictDamagePerHit_使用者の与ダメージ倍率を含める()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        var predicted = AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(AbilityTarget.Single, 0f), _user, _target, CreateContext());

        Assert.AreEqual(DealtDownDamage, predicted);
    }

    // 1発の予測は、実際にExecuteしたときの1発のダメージと一致する(使用者に濡鳥・対象に青龍: 99)
    [Test]
    public void PredictDamagePerHit_予測は実際のダメージと一致する()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);
        _f.Manager.TryApply(_target.Id, _assets.CreateSeiryu(), _user);
        var ability = _f.CreateAbility(AbilityTarget.Single, 0f);
        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _user, _target, CreateContext());

        var request = _f.Execute(ability, _user, new AbilityMotionState(), _target);

        Assert.AreEqual(ReductionBattleFixture.DamageOf(request, 0, _target), predicted);
    }

    // 対象に付いた濡鳥の怨念は、予測でも受けるダメージを変えない(100)
    [Test]
    public void PredictDamagePerHit_対象に付いた与ダメージ倍率は含めない()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _user);

        var predicted = AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(AbilityTarget.Single, 0f), _user, _target, CreateContext());

        Assert.AreEqual(BaseDamage, predicted);
    }

    // 合計の予測は、すべてのヒットに倍率が掛かる(3ヒット: 97 × 3 = 291)
    [Test]
    public void PredictTotalDamage_すべてのヒットに与ダメージ倍率を含める()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        var predicted = AbilityExecutor.PredictTotalDamage(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3), _user, _target, CreateContext());

        Assert.AreEqual(DealtDownDamage * 3, predicted);
    }

    // 予測は、与ダメージ倍率を IAbilityContext から読む。既定(GetDamageDealtMultiplier を実装しない文脈)では1として扱い、倍率なしの値になる
    [Test]
    public void PredictDamagePerHit_既定の文脈では与ダメージ倍率は1()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        var predicted = AbilityExecutor.PredictDamagePerHit(_f.CreateAbility(AbilityTarget.Single, 0f), _user, _target, new MinimalAbilityContext());

        Assert.AreEqual(BaseDamage, predicted);
    }

    // IAbilityContext.GetDamageDealtMultiplier の既定実装は1を返す
    [Test]
    public void IAbilityContext_GetDamageDealtMultiplierの既定は1()
    {
        IAbilityContext context = new MinimalAbilityContext();

        Assert.AreEqual(1f, context.GetDamageDealtMultiplier(_user.Id));
    }

    // AbilityContext.GetDamageDealtMultiplier は、そのキャラに付いた効果の与ダメージ倍率を返す(0.97)
    [Test]
    public void AbilityContext_GetDamageDealtMultiplierは付いた効果の倍率を返す()
    {
        _f.Manager.TryApply(_user.Id, _assets.CreateNureba(), _target);

        Assert.AreEqual(0.97f, CreateContext().GetDamageDealtMultiplier(_user.Id), 0.00001f);
    }

    IAbilityContext CreateContext() => new AbilityContext(_user, _f.Characters, _f.Manager, _f.SpecialParameterManager);

    // 既定実装のあるメンバー(GetDamageTakenMultiplier・GetDamageDealtMultiplier)を実装しない、最小の文脈
    class MinimalAbilityContext : IAbilityContext
    {
        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();
        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 100;
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
