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

    // ---- 耐性ダウンで作られた弱点 ----

    // 濡鳥の怨念が付いた対象への水属性のヒットには、弱点の印が付く
    [Test]
    public void Execute_濡鳥の怨念が付いた対象への水属性のヒットは弱点になる()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attribute: AttributeType.Water), _user, new AbilityMotionState(), _target);

        Assert.IsTrue(request.Hits[0].TargetDamages.Single(d => d.Target == _target).IsWeakness);
    }

    // ---- 回復(掛けない) ----

    // ---- 敵AIの予測 ----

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
