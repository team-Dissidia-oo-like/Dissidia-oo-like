using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// アドレナリン(AdrenalineBuffDataAsset)による、ヒットの順番に応じたダメージの倍率が、AbilityExecutor のヒットの内訳に入ることの検証。
// 根拠: チケット#364 実装方針「2. アドレナリン」
// - 持ち主が使う技のダメージを、ヒットの順番で上げる。1発目(hitIndex=0)は倍率1、2発目1.05、3発目1.10…(1 + DamageRatePerHit × hitIndex)
// - AbilityExecutor のヒットの内訳を作る処理で、各ヒットのダメージに掛ける(他の倍率と掛け合わせる)。回復量には掛けない
// - 連続切りが自分で付けるアドレナリン(TriggeredBuffs)がその技から効く
// 共通の数値: 使用者の攻撃力100・威力0・対象の守備力0・耐性なし → 倍率なしの1発は100。
//   アドレナリン(0.05)なら 100 / 105 / 110。丸めが .5 にならない値で組む
public class AbilityExecutor_Adrenaline_Test
{
    const float UserAttack = 100f;

    ReductionBattleFixture _f;
    List<Object> _created;
    CharacterStatus _user;    // 攻撃する側(味方0)
    CharacterStatus _ally;    // 味方1
    CharacterStatus _target;  // 攻撃される側(敵0)
    CharacterStatus _target2; // 攻撃される側(敵1)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 2);
        _created = new List<Object>();
        _user = _f.Players[0];
        _ally = _f.Players[1];
        _target = _f.Enemies[0];
        _target2 = _f.Enemies[1];
        _user.Attack = UserAttack;
        _f.AssertParticipants(_user, _ally, _target, _target2);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _f.Dispose();
    }

    AdrenalineBuffDataAsset CreateAdrenaline(string name = "アドレナリン")
    {
        var asset = ScriptableObject.CreateInstance<AdrenalineBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        _created.Add(asset);
        return asset;
    }

    void GiveAdrenaline(CharacterStatus owner, AdrenalineBuffDataAsset asset = null) =>
        Assert.IsTrue(_f.Manager.TryApply(owner.Id, asset ?? CreateAdrenaline(), owner), "前提: アドレナリンが付かなかった");

    static int[] DamagesOf(AbilityMotionRequest request, CharacterStatus target) =>
        Enumerable.Range(0, request.Hits.Count).Select(i => ReductionBattleFixture.DamageOf(request, i, target)).ToArray();

    // アドレナリンが無ければ、すべてのヒットが同じダメージ(100 / 100 / 100)
    [Test]
    public void Execute_アドレナリンが無ければすべてのヒットが同じ()
    {
        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(new[] { 100, 100, 100 }, DamagesOf(request, _target));
    }

    // アドレナリンが付いていれば、1発目100・2発目105・3発目110
    [Test]
    public void Execute_アドレナリンでヒットごとにダメージが5パーセントずつ上がる()
    {
        GiveAdrenaline(_user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(new[] { 100, 105, 110 }, DamagesOf(request, _target));
    }

    // 1発だけの技では、アドレナリンがあっても倍率は1(100)
    [Test]
    public void Execute_1発だけの技では変わらない()
    {
        GiveAdrenaline(_user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 1), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(new[] { 100 }, DamagesOf(request, _target));
    }

    // DamageRatePerHitを変えたアドレナリンなら、その割合で上がる(0.1 → 100 / 110 / 120)
    [Test]
    public void Execute_DamageRatePerHitの割合で上がる()
    {
        var adrenaline = CreateAdrenaline();
        adrenaline.DamageRatePerHit = 0.1f;
        GiveAdrenaline(_user, adrenaline);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(new[] { 100, 110, 120 }, DamagesOf(request, _target));
    }

    // 全体攻撃では、各対象の同じ順番のヒットに同じ倍率が掛かる(どちらの敵も 100 / 105)
    [Test]
    public void Execute_全体攻撃ではどの対象にもヒットの順番の倍率が掛かる()
    {
        GiveAdrenaline(_user);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.All, 0f, attackCount: 2), _user, new AbilityMotionState());

        CollectionAssert.AreEqual(new[] { 100, 105 }, DamagesOf(request, _target));
        CollectionAssert.AreEqual(new[] { 100, 105 }, DamagesOf(request, _target2));
    }

    // 技自身が付けるアドレナリン(TriggeredBuffs)は、その技のダメージから効く(連続切り)
    [Test]
    public void Execute_技自身が付けるアドレナリンはその技から効く()
    {
        var ability = _f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3);
        ability.TriggeredBuffs = new BuffDataAsset[] { CreateAdrenaline() };

        var request = _f.Execute(ability, _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(new[] { 100, 105, 110 }, DamagesOf(request, _target));
    }

    // 他の倍率(対象の被ダメージ軽減50%)と掛け合わせる(攻撃力200: 200×0.5 / 210×0.5 / 220×0.5 = 100 / 105 / 110)
    [Test]
    public void Execute_被ダメージ軽減と掛け合わせる()
    {
        _user.Attack = 200f;
        GiveAdrenaline(_user);
        _f.Manager.TryApply(_target.Id, _f.CreateReductionBuff("半減", 0.5f, false, 3), _target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(new[] { 100, 105, 110 }, DamagesOf(request, _target));
    }

    // 対象に付いたアドレナリンは、使用者の与えるダメージを変えない(100 / 100 / 100)
    [Test]
    public void Execute_対象に付いたアドレナリンは使用者のダメージを変えない()
    {
        GiveAdrenaline(_target);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 0f, attackCount: 3), _user, new AbilityMotionState(), _target);

        CollectionAssert.AreEqual(new[] { 100, 100, 100 }, DamagesOf(request, _target));
    }

    // 回復量にはヒットの倍率を掛けない(威力0 + 攻撃力100 = 100 が3回)
    [Test]
    public void Execute_回復量には掛けない()
    {
        GiveAdrenaline(_user);
        _ally.SetCurrentHp(1);
        var heal = _f.CreateAbility(AbilityTarget.SingleAlly, 0f, attackCount: 3);
        heal.EffectType = AbilityEffectType.Heal;

        var request = _f.Execute(heal, _user, new AbilityMotionState(), _ally);

        CollectionAssert.AreEqual(new[] { 100, 100, 100 }, DamagesOf(request, _ally));
    }
}
