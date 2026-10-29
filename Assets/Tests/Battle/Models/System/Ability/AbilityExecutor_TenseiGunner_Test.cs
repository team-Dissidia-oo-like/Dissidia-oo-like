using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 天性の銃使い(バフの無い敵へのクリティカル率+40%)が、どの対象に・どの時点の状態で効くかの検証。
// 根拠: Spec-Documents(ticket/329、PR #77) システム/状態効果/個別効果.md(天性の銃使い・CriticalRateBuffDataAsset・StatusEffectManager.GetCriticalRate)、
//       システム/アビリティ実行.md「クリティカル」、設計判断/アビリティ実行.md D-216(バフの有無は技を選んだ時点の対象のバフの数。使用者は自身のTriggeredBuffsを付けた後)、
//       設計判断/状態効果/個別効果.md D-215(率は加算)、アビリティ実行.md 設計判断の補足(かばったときは、攻撃を受けるかばうキャラのバフの数)
// 設計書から決めきれず、こう仮定した点は CriticalBattleFixture の冒頭を参照。そのほか:
// - 「バフ」は BuffDataAsset とその派生(かばう・被ダメージ軽減・聖なる護りなど)。DebuffDataAsset とトラップ(TrapDebuffDataAsset)は数えない
// - 実アセット「天性の銃使い」「EX-ミラージュスワップ」の中身(実装後にクリティカル率+40%・条件付きになっていること)は、実アセットの読み込みで検証する
// 共通の数値: 使用者の攻撃力20・威力20・対象の守備力0 → クリティカルでない1発は40、クリティカルなら60
public class AbilityExecutor_TenseiGunner_Test
{
    const string TenseiPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/天性の銃使い.asset";
    const string MirageSwapPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Thief/EX-ミラージュスワップ.asset";

    CriticalBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _user;  // 盗賊(味方0)。天性の銃使いを使う
    CharacterStatus _t0;    // 敵0
    CharacterStatus _t1;    // 敵1
    CriticalRateBuffDataAsset _tensei;

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 2, enemyCount: 2);
        _state = new AbilityMotionState();
        _user = _f.Players[0];
        _t0 = _f.Enemies[0];
        _t1 = _f.Enemies[1];
        _user.Attack = CriticalBattleFixture.UserAttack;
        _tensei = _f.CreateTenseiGunner();
        _f.Base.AssertParticipants(_user, _f.Players[1], _t0, _t1);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 相手にバフが1つも付いていないとき ----

    // バフの無い敵への攻撃は率が40%になる: 乱数39は通り(60)、40は通らない(40)
    [TestCase(39, true)]
    [TestCase(40, false)]
    public void Execute_バフの無い敵には率40パーセントで判定される(int roll, bool expectedCritical)
    {
        _f.Give(_user, _tensei);
        _f.Random.Enqueue(roll);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        var hit = CriticalBattleFixture.HitOf(request, 0, _t0);
        Assert.AreEqual(expectedCritical, hit.IsCritical);
        Assert.AreEqual(expectedCritical ? 60 : 40, hit.Damage);
    }

    // 天性の銃使いが付いていなければ、バフの無い敵にもクリティカルは出ない(乱数を引かない)
    [Test]
    public void Execute_天性の銃使いが無ければバフの無い敵にもクリティカルしない()
    {
        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsEmpty(_f.Random.Calls);
        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // ---- 相手にバフが付いているとき ----

    // 敵にバフが1つでも付いていれば+0%: 率は基本の0%のままなので、乱数を引かずクリティカルは出ない
    [Test]
    public void Execute_バフが付いた敵にはクリティカルしない()
    {
        _f.Give(_user, _tensei);
        _f.Give(_t0, _f.Base.CreateBuff("攻撃力アップ"));

        var request = _f.Execute(_f.CreateSingleAbility(attackCount: 3), _user, _state, _t0);

        Assert.IsEmpty(_f.Random.Calls);
        CollectionAssert.AreEqual(new[] { false, false, false }, CriticalBattleFixture.CriticalFlags(request, _t0));
        CollectionAssert.AreEqual(new[] { 40, 40, 40 }, CriticalBattleFixture.Damages(request, _t0));
    }

    // 数えるのはバフだけ: デバフだけが付いた敵はバフが1つも付いていない扱いで、率40%で判定される
    [Test]
    public void Execute_デバフだけが付いた敵はバフが無い扱いになる()
    {
        _f.Give(_user, _tensei);
        _f.Give(_t0, _f.Base.CreateDebuff("毒"));
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // トラップ(デバフの一種)も数えない: トラップだけが付いた敵はバフが無い扱い
    [Test]
    public void Execute_トラップだけが付いた敵はバフが無い扱いになる()
    {
        _f.Give(_user, _tensei);
        _f.Give(_t0, _f.Base.CreateTrap("トラップ", TrapScope.Self, 40f, 0.5f), _f.Players[1]);
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // バフの種類は問わない: 被ダメージ軽減(反撃の構え)・聖なる護り・かばうが付いていても、バフが付いている扱いでクリティカルしない
    [TestCase("counter")]
    [TestCase("holy")]
    [TestCase("cover")]
    public void Execute_どの種類のバフでも付いていればクリティカルしない(string kind)
    {
        _f.Give(_user, _tensei);
        switch (kind)
        {
            case "counter":
                _f.Give(_t0, _f.Base.CreateCounterStance());
                break;
            case "holy":
                _f.Give(_t0, _f.Base.CreateHolyProtection());
                break;
            default:
                _f.Give(_t0, _f.CreateCoverBuff()); // 付与者は本人なので、かばいは起きない(すり替わらない)
                break;
        }

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsEmpty(_f.Random.Calls);
        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // 天性の銃使いの効果は使用者のものだけ: 対象が天性の銃使いを持っていても、使用者の率は上がらず、対象にバフが付いている扱いにもなる
    [Test]
    public void Execute_対象が持つ天性の銃使いは使用者の率を上げない()
    {
        _f.Give(_t0, _tensei);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsEmpty(_f.Random.Calls);
        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // ---- 対象ごと ----

    // 全体攻撃では対象ごとに見る: バフが付いた敵0は乱数を引かず非クリティカル、バフの無い敵1だけ1ヒットごとに判定される
    [Test]
    public void Execute_全体攻撃ではバフの無い敵だけが判定される()
    {
        _f.Give(_user, _tensei);
        _f.Give(_t0, _f.Base.CreateBuff("攻撃力アップ"));
        _f.Random.Enqueue(0, 99);

        var request = _f.Execute(_f.CreateAllAbility(attackCount: 2), _user, _state);

        Assert.AreEqual(2, _f.Random.Calls.Count, "バフの無い敵1の2ヒットぶんだけ引くはず");
        CollectionAssert.AreEqual(new[] { false, false }, CriticalBattleFixture.CriticalFlags(request, _t0));
        CollectionAssert.AreEqual(new[] { true, false }, CriticalBattleFixture.CriticalFlags(request, _t1));
    }

    // ---- かばう ----

    // かばったときは、攻撃を受けるかばうキャラ(騎士)のバフの数で見る。かばわれた味方にはかばうのバフが付いているが、それは数えない
    [Test]
    public void Execute_かばったときはかばうキャラのバフの数で見る()
    {
        var enemy = _t0;
        var covered = _f.Players[0];
        var knight = _f.Players[1];
        enemy.Attack = CriticalBattleFixture.UserAttack;
        _f.Give(enemy, _tensei);
        _f.Give(covered, _f.CreateCoverBuff(), knight);
        _f.Random.Enqueue(0);

        var request = _f.Execute(_f.CreateSingleAbility(), enemy, _state, covered);

        Assert.AreSame(knight, request.Hits[0].TargetDamages.Single().Target, "前提: 騎士にすり替わっている");
        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, knight).IsCritical, "騎士にバフが無いのでクリティカルになるはず");
    }

    // かばうキャラ(騎士)にバフが付いていれば、かばわれた味方が無バフでも(かばうのバフ以外)クリティカルしない
    [Test]
    public void Execute_かばうキャラにバフが付いていればクリティカルしない()
    {
        var enemy = _t0;
        var covered = _f.Players[0];
        var knight = _f.Players[1];
        enemy.Attack = CriticalBattleFixture.UserAttack;
        _f.Give(enemy, _tensei);
        _f.Give(covered, _f.CreateCoverBuff(), knight);
        _f.Give(knight, _f.Base.CreateBuff("攻撃力アップ"));

        var request = _f.Execute(_f.CreateSingleAbility(), enemy, _state, covered);

        Assert.IsEmpty(_f.Random.Calls);
        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, knight).IsCritical);
    }

    // ---- 判定の時点 ----

    // バフの有無は技を選んだ時点で見る: 追加効果で敵のバフが外れても(モーションの決まった瞬間)、選んだ時点でバフがあった敵にはクリティカルが出ない
    [Test]
    public void Execute_追加効果で敵のバフが外れても選んだ時点の状態で判定される()
    {
        _f.Give(_user, _tensei);
        _f.Give(_t0, _f.Base.CreateBuff("攻撃力アップ"));
        var ability = CreateAbilityWithAdditionalEffect((manager, targetIds) =>
        {
            foreach (var id in targetIds)
            {
                manager.TryRemoveOneBuff(id);
            }
        });

        var request = _f.Execute(ability, _user, _state, _t0);
        _state.NotifyAdditionalEffect();

        Assert.IsEmpty(_f.Base.Manager.GetActiveEffects(_t0.Id), "前提: 追加効果でバフが外れている");
        Assert.IsEmpty(_f.Random.Calls);
        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // 追加効果で敵にバフが付いても、選んだ時点でバフが無かった敵には、全ヒットがそのまま判定済みの値(クリティカル)で出る
    [Test]
    public void Execute_追加効果で敵にバフが付いても選んだ時点の状態で判定される()
    {
        _f.Give(_user, _tensei);
        _f.Random.Enqueue(0, 0);
        var buff = _f.Base.CreateBuff("攻撃力アップ");
        var ability = CreateAbilityWithAdditionalEffect((manager, targetIds) =>
        {
            foreach (var id in targetIds)
            {
                manager.TryApply(id, buff);
            }
        }, attackCount: 2);

        var request = _f.Execute(ability, _user, _state, _t0);
        _state.NotifyAdditionalEffect();

        Assert.IsNotEmpty(_f.Base.Manager.GetActiveEffects(_t0.Id), "前提: 追加効果でバフが付いている");
        CollectionAssert.AreEqual(new[] { true, true }, CriticalBattleFixture.CriticalFlags(request, _t0));
        CollectionAssert.AreEqual(new[] { 60, 60 }, CriticalBattleFixture.Damages(request, _t0));
    }

    // 使用者が自分に付けるバフは判定の前に付く: 技のTriggeredBuffsで天性の銃使いを自分に付ける技は、その技自身のヒットからバフの無い敵に+40%が乗る
    [Test]
    public void Execute_自分に天性の銃使いを付ける技はその技自身のヒットから効く()
    {
        var ability = _f.Base.CreateAbility(AbilityTarget.All, CriticalBattleFixture.Power, attackCount: 1);
        ability.TriggeredBuffs = new BuffDataAsset[] { _tensei };
        Assert.IsFalse(_f.Base.Has(_user, _tensei), "前提: 技を使う前は天性の銃使いが付いていない");
        _f.Random.Enqueue(0, 0);

        var request = _f.Execute(ability, _user, _state);

        Assert.IsTrue(_f.Base.Has(_user, _tensei), "前提: 技で自分に付いている");
        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
        Assert.IsTrue(CriticalBattleFixture.HitOf(request, 0, _t1).IsCritical);
    }

    // ---- 実アセット ----

    // 実アセット「天性の銃使い」は、バフの無い敵に+40%のクリティカル率を足す: 付けて撃つと、乱数39は通り、40は通らない
    [TestCase(39, true)]
    [TestCase(40, false)]
    public void 実アセットの天性の銃使いはバフの無い敵に率40パーセントで効く(int roll, bool expectedCritical)
    {
        var real = AssetDatabase.LoadAssetAtPath<BuffDataAsset>(TenseiPath);
        Assert.IsNotNull(real, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsInstanceOf<CriticalRateBuffDataAsset>(real);
        _f.Give(_user, real);
        _f.Random.Enqueue(roll);

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.AreEqual(expectedCritical, CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // 実アセットの天性の銃使いは、バフの付いた敵には効かない
    [Test]
    public void 実アセットの天性の銃使いはバフの付いた敵には効かない()
    {
        var real = AssetDatabase.LoadAssetAtPath<BuffDataAsset>(TenseiPath);
        Assert.IsNotNull(real, "アセットが読み込めないとこのテストの意味がないため");
        _f.Give(_user, real);
        _f.Give(_t0, _f.Base.CreateBuff("攻撃力アップ"));

        var request = _f.Execute(_f.CreateSingleAbility(), _user, _state, _t0);

        Assert.IsEmpty(_f.Random.Calls);
        Assert.IsFalse(CriticalBattleFixture.HitOf(request, 0, _t0).IsCritical);
    }

    // 実アセットのミラージュスワップは、自分に天性の銃使いを付けてから撃つので、バフの無い敵への3ヒットすべてがその技自身で判定される
    // (ミラージュスワップ自身の攻撃にも+40%が乗る)。乱数が通れば全ヒットがクリティカル
    [Test]
    public void 実アセットのミラージュスワップ自身の攻撃にも天性の銃使いが効く()
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(MirageSwapPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");
        _f.Random.Enqueue(Enumerable.Repeat(0, 6).ToArray()); // 3ヒット × 敵2体

        var request = _f.Execute(ability, _user, _state);

        Assert.AreEqual(3, request.Hits.Count, "前提: ミラージュスワップは3ヒット");
        Assert.AreEqual(6, _f.Random.Calls.Count);
        Assert.IsTrue(request.Hits.SelectMany(h => h.TargetDamages).All(d => d.IsCritical));
    }

    // 実アセットのミラージュスワップで、乱数が通らない値(40)なら、どのヒットもクリティカルにならない(率が40%を超えない)
    [Test]
    public void 実アセットのミラージュスワップの率は40パーセントを超えない()
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(MirageSwapPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");
        _f.Random.Enqueue(Enumerable.Repeat(40, 6).ToArray());

        var request = _f.Execute(ability, _user, _state);

        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsCritical));
    }

    // ---- helpers ----

    // 追加効果(モーションの決まった瞬間に1回呼ばれる)でテスト側の処理を実行する単体攻撃
    AbilityDataAsset CreateAbilityWithAdditionalEffect(System.Action<StatusEffectManager, IReadOnlyList<string>> effect, int attackCount = 1)
    {
        var ability = _f.Track(UnityEngine.ScriptableObject.CreateInstance<AdditionalEffectAbility>());
        ability.Name = "追加効果つき";
        ability.Power = CriticalBattleFixture.Power;
        ability.AttackCount = attackCount;
        ability.Target = AbilityTarget.Single;
        ability.Effect = effect;
        return ability;
    }

    class AdditionalEffectAbility : AbilityDataAsset
    {
        public System.Action<StatusEffectManager, IReadOnlyList<string>> Effect;

        public override void ApplyAdditionalEffect(
            string userId, IReadOnlyList<string> targetIds, StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator, IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            Effect?.Invoke(statusEffectManager, targetIds);
        }
    }
}
