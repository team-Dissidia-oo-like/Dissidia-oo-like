using System.Collections.Generic;
using NUnit.Framework;

// ExChargeManager が、AbilityMotionState.OnMotionFinished(モーション1回ぶんの対象ごとの合計ダメージ)から
// 被ダメージのチャージを足すことの検証。
// 根拠: Spec-Documents main システム/EXチャージ.md「溜まり方 > 被ダメージ」「気をつける点」、設計判断/EXチャージ.md D-261
//   - 1つの技で受けたダメージの合計で1回だけ計算する(多段でもヒットごとには足さない)
//   - 最大HPの1%につき +1。端数は切り捨て。1回で増えるのは +30 まで
//   - 合計ダメージが最大HPの5%に満たなければ溜まらない。ダメージ0のときも溜まらない
//   - 出どころ(敵の技・反撃・トラップ)は問わない。回復では溜まらない
//   - 足す量は計算上のダメージ(AbilityHitTargetDamage.Damage)で決め、HPが残り少なく実際の減少が小さくてもそのまま使う
// モーションは本物の AbilityMotionState に RequestMotion → NotifyHit → NotifyMotionFinished の順で流す。
// 仮定したシグネチャは ExChargeTestFixture の冒頭コメント参照。
public class ExChargeManager_DamageCharge_Test
{
    ExChargeTestFixture _f;
    AbilityDataAsset _ex;
    AbilityDataAsset _normal;

    [SetUp]
    public void SetUp()
    {
        _f = new ExChargeTestFixture();
        _ex = _f.CreateAbility("EX-サンダークレイモア", chargeRequired: 100);
        _normal = _f.CreateAbility("斬撃", chargeRequired: 0);
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    CharacterStatus CreateTarget(int maxHp, string id = "player") =>
        _f.CreateCharacter(id, maxHp, CharacterTeam.Player, _normal, _ex);

    // ---- 量の計算(最大HPの割合・切り捨て・下限・上限) ----

    // 1つの技で受けた合計ダメージから、最大HPの1%につき+1を足す。下限(5%)・上限(+30)・切り捨てを境界値で確かめる
    [TestCase(100, 10, 10, TestName = "最大HPの10%なら+10")]
    [TestCase(1000, 100, 10, TestName = "最大HPが違っても割合で決まり10%なら+10")]
    [TestCase(1000, 109, 10, TestName = "端数は切り捨てて10.9%なら+10")]
    [TestCase(1000, 50, 5, TestName = "下限ちょうど5%なら+5")]
    [TestCase(1000, 49, 0, TestName = "下限にわずかに満たない4.9%なら溜まらない")]
    [TestCase(100, 4, 0, TestName = "下限未満の4%なら溜まらない")]
    [TestCase(100, 5, 5, TestName = "最大HP100で5%ちょうどなら+5")]
    [TestCase(100, 1, 0, TestName = "1%は下限未満で溜まらない")]
    [TestCase(100, 29, 29, TestName = "上限の手前29%なら+29")]
    [TestCase(100, 30, 30, TestName = "上限ちょうど30%なら+30")]
    [TestCase(100, 31, 30, TestName = "上限を超える31%は+30で切る")]
    [TestCase(100, 80, 30, TestName = "大きなダメージでも+30で切る")]
    [TestCase(1000, 309, 30, TestName = "30.9%は切り捨てても上限の+30")]
    public void OnMotionFinished_合計ダメージの割合から足す量が決まる(int maxHp, int damage, int expectedIncrease)
    {
        var target = CreateTarget(maxHp);

        _f.ReceiveDamage(target, damage);

        Assert.AreEqual(50 + expectedIncrease, _f.Charge(target, _ex));
    }

    // ダメージ0のヒットだけを受けたときは溜まらない
    [Test]
    public void OnMotionFinished_ダメージ0なら溜まらない()
    {
        var target = CreateTarget(100);

        _f.ReceiveDamage(target, 0);

        Assert.AreEqual(50, _f.Charge(target, _ex));
    }

    // ---- 1つの技の合計で1回だけ ----

    // 多段攻撃で、1ヒットずつなら下限未満(4%×3)でも、合計(12%)が下限以上なら合計で+12される
    [Test]
    public void OnMotionFinished_多段攻撃は合計で下限を判定する()
    {
        var target = CreateTarget(100);

        _f.ReceiveDamage(target, 4, 4, 4);

        Assert.AreEqual(62, _f.Charge(target, _ex));
    }

    // 多段攻撃で、1ヒットずつ上限(20%×3)を掛けず、合計(60%)に1回だけ上限を掛けて+30になる
    [Test]
    public void OnMotionFinished_多段攻撃は合計に1回だけ上限を掛ける()
    {
        var target = CreateTarget(100);

        _f.ReceiveDamage(target, 20, 20, 20);

        Assert.AreEqual(80, _f.Charge(target, _ex));
    }

    // 別々の技(モーション2回)で受けたダメージは、それぞれで計算して足される(+20を2回)
    [Test]
    public void OnMotionFinished_別々の技はそれぞれで足される()
    {
        var target = CreateTarget(100);

        _f.ReceiveDamage(target, 20);
        _f.ReceiveDamage(target, 20);

        Assert.AreEqual(90, _f.Charge(target, _ex));
    }

    // 別々の技の、それぞれ下限未満のダメージ(4%を2回)は、技をまたいで合算されず溜まらない
    [Test]
    public void OnMotionFinished_下限未満のダメージは技をまたいで合算されない()
    {
        var target = CreateTarget(100);

        _f.ReceiveDamage(target, 4);
        _f.ReceiveDamage(target, 4);

        Assert.AreEqual(50, _f.Charge(target, _ex));
    }

    // 1回の上限は技ごと: 上限を超える技を2回受ければ+30が2回足される
    [Test]
    public void OnMotionFinished_上限は技ごとに掛かる()
    {
        var target = CreateTarget(100);
        _f.Manager.NotifyAbilityUsed(target, _ex);
        Assert.AreEqual(0, _f.Charge(target, _ex), "事前条件として0から始めること");

        _f.ReceiveDamage(target, 40);
        _f.ReceiveDamage(target, 40);

        Assert.AreEqual(60, _f.Charge(target, _ex));
    }

    // ---- 満タンで止まる ----

    // 満タン手前(90)で+30の被ダメージを受けても、必要量(100)で止まる
    [Test]
    public void OnMotionFinished_必要量を超える分は捨てる()
    {
        var target = CreateTarget(100);
        _f.UseTimes(target, _normal, 2);
        Assert.AreEqual(90, _f.Charge(target, _ex), "事前条件として90であること");

        _f.ReceiveDamage(target, 30);

        Assert.AreEqual(100, _f.Charge(target, _ex));
    }

    // EXを使って0に戻った後の被ダメージは、0から足される(半分からやり直さない)
    [Test]
    public void OnMotionFinished_0に戻った後は0から足される()
    {
        var target = CreateTarget(100);
        _f.Manager.NotifyAbilityUsed(target, _ex);

        _f.ReceiveDamage(target, 10);

        Assert.AreEqual(10, _f.Charge(target, _ex));
    }

    // ---- 誰に足すか ----

    // 被ダメージのチャージは、受けたキャラのチャージを持つアビリティすべてに足される
    [Test]
    public void OnMotionFinished_受けたキャラのチャージを持つアビリティすべてに足される()
    {
        var ex2 = _f.CreateAbility("EX-メテオ", chargeRequired: 100);
        var target = _f.CreateCharacter("player", 100, CharacterTeam.Player, _normal, _ex, ex2);

        _f.ReceiveDamage(target, 10);

        Assert.AreEqual(60, _f.Charge(target, _ex));
        Assert.AreEqual(60, _f.Charge(target, ex2));
    }

    // 1つの技で複数の対象が受けたときは、対象ごとにその対象の合計と最大HPで計算する
    [Test]
    public void OnMotionFinished_複数の対象は対象ごとに計算する()
    {
        var a = CreateTarget(100, "a");
        var b = CreateTarget(200, "b");
        var hit = new AbilityHit(new List<AbilityHitTargetDamage>
        {
            new AbilityHitTargetDamage(a, 10),
            new AbilityHitTargetDamage(b, 10),
        });

        _f.PlayMotion("enemy", hit);

        Assert.AreEqual(60, _f.Charge(a, _ex), "最大HP100で10ダメージは10%");
        Assert.AreEqual(55, _f.Charge(b, _ex), "最大HP200で10ダメージは5%");
    }

    // 1つの技で、ある対象は下限以上・別の対象は下限未満のとき、下限以上の対象だけ溜まる
    [Test]
    public void OnMotionFinished_下限未満の対象だけ溜まらない()
    {
        var a = CreateTarget(100, "a");
        var b = CreateTarget(1000, "b");
        var hit = new AbilityHit(new List<AbilityHitTargetDamage>
        {
            new AbilityHitTargetDamage(a, 10),
            new AbilityHitTargetDamage(b, 10),
        });

        _f.PlayMotion("enemy", hit);

        Assert.AreEqual(60, _f.Charge(a, _ex));
        Assert.AreEqual(50, _f.Charge(b, _ex));
    }

    // ダメージを受けていないキャラには足されない
    [Test]
    public void OnMotionFinished_受けていないキャラには足されない()
    {
        var target = CreateTarget(100, "target");
        var bystander = CreateTarget(100, "bystander");

        _f.ReceiveDamage(target, 20);

        Assert.AreEqual(50, _f.Charge(bystander, _ex));
    }

    // 与ダメージでは溜まらない: 攻撃した側(要求のActorId)のチャージは変わらない
    [Test]
    public void OnMotionFinished_攻撃した側には足されない()
    {
        var attacker = CreateTarget(100, "attacker");
        var target = CreateTarget(100, "target");
        var hit = new AbilityHit(new List<AbilityHitTargetDamage> { new AbilityHitTargetDamage(target, 20) });

        _f.PlayMotion(attacker.Id, hit);

        Assert.AreEqual(50, _f.Charge(attacker, _ex));
    }

    // チャージの要らないアビリティしか持たないキャラがダメージを受けても、例外にならず残量も持たない
    [Test]
    public void OnMotionFinished_EXを持たないキャラが受けても例外にならない()
    {
        var target = _f.CreateCharacter("noEx", 100, CharacterTeam.Player, _normal);

        Assert.DoesNotThrow(() => _f.ReceiveDamage(target, 20));
        Assert.IsNull(_f.Charge(target, _normal));
    }

    // 敵も同じ仕組みで、被ダメージで敵のEXのチャージが溜まる
    [Test]
    public void OnMotionFinished_敵が受けても敵のEXが溜まる()
    {
        var enemy = _f.CreateCharacter("enemy", 100, CharacterTeam.Enemy, _normal, _ex);

        _f.ReceiveDamage(enemy, 10);

        Assert.AreEqual(60, _f.Charge(enemy, _ex));
    }

    // ---- 回復 ----

    // 回復のヒットだけを受けたときは溜まらない
    [Test]
    public void OnMotionFinished_回復では溜まらない()
    {
        var target = CreateTarget(100);
        target.SetCurrentHp(50);
        var hit = new AbilityHit(new List<AbilityHitTargetDamage> { new AbilityHitTargetDamage(target, 30, isHeal: true) });

        _f.PlayMotion("ally", hit);

        Assert.AreEqual(50, _f.Charge(target, _ex));
    }

    // ダメージと回復が混ざった技では、回復を合計に含めず(差し引きもせず)ダメージだけで計算する
    [Test]
    public void OnMotionFinished_回復は合計ダメージに含めない()
    {
        var target = CreateTarget(100);
        var damageHit = new AbilityHit(new List<AbilityHitTargetDamage> { new AbilityHitTargetDamage(target, 10) });
        var healHit = new AbilityHit(new List<AbilityHitTargetDamage> { new AbilityHitTargetDamage(target, 30, isHeal: true) });

        _f.PlayMotion("enemy", damageHit, healHit);

        Assert.AreEqual(60, _f.Charge(target, _ex));
    }

    // ---- 計算上のダメージで決める ----

    // HPが残り少なく実際の減少(10)が計算上のダメージ(20)より小さくても、計算上のダメージで+20足す
    [Test]
    public void OnMotionFinished_HPが残り少なくても計算上のダメージで足す()
    {
        var target = CreateTarget(100);
        target.SetCurrentHp(10);

        _f.ReceiveDamage(target, 20);

        Assert.AreEqual(70, _f.Charge(target, _ex));
    }

    // ---- 出どころを問わない ----

    // トラップの要求(行為者のモーション名が空)で受けたダメージでも溜まる
    [Test]
    public void OnMotionFinished_トラップのダメージでも溜まる()
    {
        var target = CreateTarget(100);
        var hits = new[] { new AbilityHit(new List<AbilityHitTargetDamage> { new AbilityHitTargetDamage(target, 10) }) };

        _f.MotionState.RequestMotion(new AbilityMotionRequest("trap", "トラップ", "", hits, AttributeType.Fire, AttackType.Magic));
        _f.MotionState.NotifyHit();
        _f.MotionState.NotifyMotionFinished();

        Assert.AreEqual(60, _f.Charge(target, _ex));
    }
}
