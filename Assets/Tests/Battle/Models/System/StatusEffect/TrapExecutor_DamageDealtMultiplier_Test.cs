using System.Linq;
using NUnit.Framework;

// トラップのダメージに、トラップを置いたキャラ(Source)の発動時点の与ダメージ倍率(濡鳥の怨念・青龍の威圧)が掛かることの検証。
// 根拠: Spec-Documents システム/状態効果/憑依斬のデバフ.md(与ダメージの減少は置いたトラップにも掛かる。トラップは発動した時点で置いたキャラに付いている倍率を使う)、
//       システム/状態効果/トラップ.md(TrapExecutor: 対象の被ダメージ軽減と、置いたキャラの発動時点の与ダメージ倍率を掛ける。
//       トラップ1つぶんの要求の作成は、手番の最初の発動と誘発で共通)、
//       設計判断/状態効果/個別効果.md D-245(トラップでは「攻撃するキャラ」を置いたキャラ(Source)とし、発動した時点で付いている倍率を使う)
// 設計書から決めきれず、こう仮定した点:
// - 誘発(CreateTriggeredRequest)で倍率を引くには StatusEffectManager が要るので、省略可能な第3引数に渡す
// 共通の数値: 元のアビリティの威力200・倍率0.5・魔術師の攻撃力0・対象の守備力0 → 倍率なしの1発は100
public class TrapExecutor_DamageDealtMultiplier_Test
{
    const float BasePower = 200f;
    const float Multiplier = 0.5f;
    const int BaseDamage = 100;
    const int DealtDownDamage = 97; // 100 × 0.97

    ReductionBattleFixture _f;
    HyoizanDebuffTestAssets _assets;
    CharacterStatus _mage;   // トラップを置いた魔術師
    CharacterStatus _holder; // トラップが付いている敵(手番のキャラ)
    CharacterStatus _enemy2; // 同じ陣営の別の敵

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 2);
        _assets = new HyoizanDebuffTestAssets();
        _mage = _f.Players[0];
        _holder = _f.Enemies[0];
        _enemy2 = _f.Enemies[1];
        _f.AssertParticipants(_mage, _holder, _enemy2);
    }

    [TearDown]
    public void TearDown()
    {
        _assets.Dispose();
        _f.Dispose();
    }

    // 倍率を持つ効果が無ければ、従来どおりのトラップのダメージ(基準)
    [Test]
    public void CreateRequests_倍率が無ければ従来どおりのダメージ()
    {
        _f.Manager.TryApply(_holder.Id, CreateSelfTrap(), _mage);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _holder));
    }

    // トラップを置いた魔術師に(置く前から)濡鳥の怨念が付いていると、トラップのダメージが3%減る(100 → 97)
    [Test]
    public void CreateRequests_置いたキャラに濡鳥の怨念が付いているとダメージが3パーセント減る()
    {
        _f.Manager.TryApply(_mage.Id, _assets.CreateNureba(), _holder);
        _f.Manager.TryApply(_holder.Id, CreateSelfTrap(), _mage);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _holder));
    }

    // 置いた時点では付いていなくても、発動した時点で置いたキャラに付いていれば倍率が掛かる
    [Test]
    public void CreateRequests_置いた後に付いたデバフも発動時点で付いていれば掛かる()
    {
        _f.Manager.TryApply(_holder.Id, CreateSelfTrap(), _mage);
        _f.Manager.TryApply(_mage.Id, _assets.CreateNureba(), _holder); // トラップを置いた後に付く

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _holder));
    }

    // 置いた時点で付いていても、発動するまでに外れていれば倍率は掛からない(置いた時点の倍率を覚えない)
    [Test]
    public void CreateRequests_置いた時点のデバフが発動前に外れていれば掛からない()
    {
        var nureba = _assets.CreateNureba();
        _f.Manager.TryApply(_mage.Id, nureba, _holder);
        _f.Manager.TryApply(_holder.Id, CreateSelfTrap(), _mage);
        _f.Manager.TryRemoveEffect(_mage.Id, nureba);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _holder));
    }

    // トラップが付いているキャラ(受ける側)に濡鳥の怨念が付いていても、トラップのダメージは変わらない
    [Test]
    public void CreateRequests_トラップを受ける側の濡鳥の怨念は関係しない()
    {
        _f.Manager.TryApply(_holder.Id, CreateSelfTrap(), _mage);
        _f.Manager.TryApply(_holder.Id, _assets.CreateNureba(), _mage);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(BaseDamage, ReductionBattleFixture.DamageOf(request, 0, _holder));
    }

    // トラップを受ける側に青龍の威圧が付いていると、トラップのダメージが2%増える(100 → 102)
    [Test]
    public void CreateRequests_トラップを受ける側に青龍の威圧が付いていると2パーセント増える()
    {
        _f.Manager.TryApply(_holder.Id, CreateSelfTrap(), _mage);
        _f.Manager.TryApply(_holder.Id, _assets.CreateSeiryu(), _mage);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(102, ReductionBattleFixture.DamageOf(request, 0, _holder));
    }

    // 陣営全員に当たるトラップでは、当たる全員に置いたキャラの倍率が掛かる
    [Test]
    public void CreateRequests_全体のトラップでは当たる全員に倍率が掛かる()
    {
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("コメット", TrapScope.AllOfTeam, BasePower, Multiplier), _mage);
        _f.Manager.TryApply(_mage.Id, _assets.CreateNureba(), _holder);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _holder), "トラップが付いた敵");
        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request, 0, _enemy2), "同じ陣営の別の敵");
    }

    // 多段のトラップでは、すべてのヒットに倍率が掛かる(2ヒットとも97)
    [Test]
    public void CreateRequests_多段のトラップではすべてのヒットに倍率が掛かる()
    {
        _f.Manager.TryApply(_holder.Id, _f.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier, attackCount: 2), _mage);
        _f.Manager.TryApply(_mage.Id, _assets.CreateNureba(), _holder);

        var request = TrapExecutor.CreateRequests(_holder, _f.Characters, _f.Manager).Single();

        CollectionAssert.AreEqual(
            new[] { DealtDownDamage, DealtDownDamage },
            Enumerable.Range(0, 2).Select(i => ReductionBattleFixture.DamageOf(request, i, _holder)).ToArray());
    }

    // 誘発(絶対の大魔導士)で発動するトラップにも、置いたキャラの発動時点の倍率が掛かる
    [Test]
    public void CreateTriggeredRequest_誘発で発動するトラップにも倍率が掛かる()
    {
        var trap = CreateSelfTrap();
        _f.Manager.TryApply(_holder.Id, trap, _mage);
        _f.Manager.TryApply(_mage.Id, _assets.CreateNureba(), _holder);
        var trigger = new TrapTrigger(_holder, _f.Manager.GetActiveEffects(_holder.Id).Single(e => e.Asset == trap));

        var request = TrapExecutor.CreateTriggeredRequest(trigger, _f.Characters, _f.Manager);

        Assert.IsTrue(request.HasValue, "前提: 要求が作られる");
        Assert.AreEqual(DealtDownDamage, ReductionBattleFixture.DamageOf(request.Value, 0, _holder));
    }

    TrapDebuffDataAsset CreateSelfTrap() => _f.CreateTrap("トラップ", TrapScope.Self, BasePower, Multiplier);
}
