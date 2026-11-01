using NUnit.Framework;

// 反撃(AbilityExecutor.ExecuteCounter)のダメージに、反撃する側の与ダメージ倍率(濡鳥の怨念・青龍の威圧)が掛かることの検証。
// 根拠: Spec-Documents システム/アビリティ実行.md「与ダメージの倍率」(反撃では反撃する側の倍率を掛ける)、
//       設計判断/状態効果/個別効果.md D-245(通常の攻撃と反撃が通るヒットの計算で、攻撃するキャラの与ダメージ倍率を掛ける)
// 仮定は CounterBattleFixture・HyoizanDebuffTestAssets の冒頭コメントを参照。
// 共通の数値: 反撃する側の攻撃力105・攻撃者の守備力5・反撃のアビリティの威力0 → 倍率なしの1発は100
public class AbilityExecutor_CounterDamageDealtMultiplier_Test
{
    const int BaseDamage = 100;
    const int DealtDownDamage = 97; // 100 × 0.97

    CounterBattleFixture _f;
    HyoizanDebuffTestAssets _assets;
    AbilityDataAsset _counterAbility;
    CharacterStatus _counterer; // 反撃する側(味方0)
    CharacterStatus _attacker;  // 攻撃者(敵0)

    [SetUp]
    public void SetUp()
    {
        _f = CounterBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _assets = new HyoizanDebuffTestAssets();
        _counterAbility = _f.Assets.CreateCounterAbility();
        _counterer = _f.Players[0];
        _attacker = _f.Enemies[0];
        _counterer.Attack = 105f;
        _attacker.Defense = 5f;
        _f.Inner.AssertParticipants(_counterer, _attacker);
    }

    [TearDown]
    public void TearDown()
    {
        _assets.Dispose();
        _f.Dispose();
    }

    // 倍率を持つ効果が無ければ、従来どおりの反撃のダメージ(基準)
    [Test]
    public void ExecuteCounter_倍率が無ければ従来どおりのダメージ()
    {
        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, new AbilityMotionState());

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _attacker));
    }

    // 反撃する側に濡鳥の怨念が付いていると、反撃のダメージが3%減る(100 → 97)
    [Test]
    public void ExecuteCounter_反撃する側に濡鳥の怨念が付いているとダメージが3パーセント減る()
    {
        _f.Manager.TryApply(_counterer.Id, _assets.CreateNureba(), _attacker);

        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, new AbilityMotionState());

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _attacker));
    }

    // 攻撃者(反撃を受ける側)に濡鳥の怨念が付いていても、反撃のダメージは変わらない(倍率は反撃する側のもの)
    [Test]
    public void ExecuteCounter_攻撃者に付いた濡鳥の怨念は反撃のダメージを変えない()
    {
        _f.Manager.TryApply(_attacker.Id, _assets.CreateNureba(), _counterer);

        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, new AbilityMotionState());

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _attacker));
    }

    // 攻撃者に青龍の威圧が付いていると、反撃で受けるダメージが2%増える(100 → 102)
    [Test]
    public void ExecuteCounter_攻撃者に青龍の威圧が付いていると受けるダメージが2パーセント増える()
    {
        _f.Manager.TryApply(_attacker.Id, _assets.CreateSeiryu(), _counterer);

        var request = _f.ExecuteCounter(_counterAbility, _counterer, _attacker, new AbilityMotionState());

        Assert.AreEqual(102, ReductionBattleFixture.DamageOf(request, 0, _attacker));
    }
}
