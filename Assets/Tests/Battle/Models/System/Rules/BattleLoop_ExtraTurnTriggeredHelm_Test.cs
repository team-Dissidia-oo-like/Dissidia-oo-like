using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

// 技が自分に付ける三日月の兜(憑依斬の形)でも、その技自身が弱点を突けば追加ターンになることの検証(ticket-395)。
// 根拠: Spec-Documents(PR #102) 設計判断/状態効果/個別効果.md D-272(兜の有無は1回目の Execute の後に確かめる。D-226 を覆す。
//       追撃の2回目では確かめ直さず1回目の後の結果を使う。追加ターンの行動では追加ターンを得ない)、
//       システム/状態効果/三日月の兜.md「ゲームとしての仕様」「登場クラス」、システム/ターン進行.md(追加ターンの仕様・全体の流れ)、
//       システム/アビリティ実行.md「技自身のデバフが効く時点」(TriggeredDebuffs はその技のダメージ計算より前に付き、弱点もデバフを付けた後の耐性で見る)・
//       「属性弱点」(耐性0未満が弱点、0は弱点ではない)・「バフによる追撃（もう一度発動）」(兜の追加ターンは1回目・2回目のどちらかで弱点を突けば得る)
// 共通の前提は ExtraTurnBattle の冒頭コメントを参照(全員HP1000・攻撃力25・守備力0・耐性なし。行動する側の技は火属性・威力15)。
// このテストの関心は追加ターンの有無なので、ダメージの値は検証しない。
// 設計書から決めきれず、こう仮定した点:
// - 「技を撃った後」に兜を見る時点は、1回目の Execute の後、1回目のモーションの終わりより前(ターン進行.md の全体の流れの順)。
//   追撃の検証では、兜を足す・外すのを1回目のモーションの後(2回目の Execute の後)に行い、この時点の細かな前後に依存しないようにした
public class BattleLoop_ExtraTurnTriggeredHelm_Test
{
    ExtraTurnBattle _battle;
    readonly List<Object> _created = new();

    [TearDown]
    public void TearDown()
    {
        _battle?.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // ---- 技が自分に兜を付ける(TriggeredBuffs) ----

    // 技が自分に兜を付けるとき、その技自身が弱点を突けば、技のモーションの後に追加ターンになる(D-272)
    [Test]
    public async Task RunAsync_技が自分に兜を付けその技で弱点を突くと追加ターンになる()
    {
        CreateWithHelmAbility();
        Weak(_battle.Enemies[0]);
        _battle.Start();
        Assert.IsFalse(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 技を撃つ前は兜が付いていない");
        _battle.ConfirmAttack();
        Assert.IsTrue(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 技で兜が付いているはず");

        _battle.PlayMotion();

        Assert.IsTrue(_battle.IsSelecting);
        Assert.AreSame(_battle.Actor, _battle.TurnManager.ExtraTurnActor.CurrentValue);
        Assert.IsEmpty(_battle.Ended);

        await _battle.StopAsync();
    }

    // 技が自分に兜を付けても、その技が弱点を突かなければ(耐性0の相手)追加ターンにならず手番が終わる
    [Test]
    public async Task RunAsync_技が自分に兜を付けても弱点を突かなければ追加ターンにならない()
    {
        CreateWithHelmAbility();
        _battle.Start();
        _battle.ConfirmAttack();
        Assert.IsTrue(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 技で兜が付いているはず");

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);
        Assert.IsNull(_battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 技が自分に付けた兜による追加ターンで同じ技を撃って弱点を突いても、さらに追加ターンにはならない(手番が終わる)
    [Test]
    public async Task RunAsync_技が付けた兜の追加ターンで同じ技を撃ってもさらに追加ターンにならない()
    {
        CreateWithHelmAbility();
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        Assert.IsTrue(_battle.IsSelecting, "前提: 追加ターンが始まっている");
        _battle.ConfirmAttack();

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting, "3回目のアビリティ選択は始まらない");
        Assert.AreEqual(2, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);
        Assert.IsNull(_battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 敵の技が自分に兜を付けるときも、その技が弱点を突けば敵の追加ターンになる(AIが選び直して2回目の技の要求が出る)
    [Test]
    public async Task RunAsync_敵の技が自分に兜を付けその技で弱点を突くと追加ターンになる()
    {
        CreateWithHelmAbility(new ExtraTurnBattle.Options { PlayerActs = false, PlayerCount = 1 });
        Weak(_battle.Players[0]);
        _battle.Start();
        Assert.AreEqual(1, _battle.ActorAttackCount, "前提: 最初の技の要求が出ている");
        Assert.IsTrue(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 技で兜が付いているはず");

        _battle.PlayMotion();

        Assert.AreEqual(2, _battle.ActorAttackCount);
        Assert.AreSame(_battle.Actor, _battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // ---- 憑依斬の形: 相手の耐性を下げるデバフ(TriggeredDebuffs) + 自分への兜(TriggeredBuffs) ----

    // 耐性0の相手でも、技が付ける耐性ダウンで弱点になり、その技自身のヒットが弱点を突いて追加ターンになる
    [Test]
    public async Task RunAsync_技の耐性ダウンで耐性0の相手の弱点を突くとその技で追加ターンになる()
    {
        CreateWithHyoizanAbility(AttributeType.Fire);
        _battle.Start();
        _battle.ConfirmAttack();
        Assert.IsTrue(AnyWeakness(_battle.Requests.Last()), "前提: 技自身のヒットが弱点を突いているはず");

        _battle.PlayMotion();

        Assert.IsTrue(_battle.IsSelecting);
        Assert.AreSame(_battle.Actor, _battle.TurnManager.ExtraTurnActor.CurrentValue);

        await _battle.StopAsync();
    }

    // 技が下げる耐性が技の属性と違えば(火の技で水耐性を下げる)、弱点を突かず、兜が付いても追加ターンにならない
    [Test]
    public async Task RunAsync_技が下げる耐性が技の属性と違えば追加ターンにならない()
    {
        CreateWithHyoizanAbility(AttributeType.Water);
        _battle.Start();
        _battle.ConfirmAttack();
        Assert.IsTrue(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 技で兜が付いているはず");
        Assert.IsFalse(AnyWeakness(_battle.Requests.Last()), "前提: 技のヒットは弱点を突いていないはず");

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 憑依斬の形の技による追加ターンで同じ技を撃って弱点を突いても、さらに追加ターンにはならない
    [Test]
    public async Task RunAsync_耐性ダウンと兜の技の追加ターンで同じ技を撃ってもさらに追加ターンにならない()
    {
        CreateWithHyoizanAbility(AttributeType.Fire);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion();
        Assert.IsTrue(_battle.IsSelecting, "前提: 追加ターンが始まっている");
        _battle.ConfirmAttack();
        Assert.IsTrue(AnyWeakness(_battle.Requests.Last()), "前提: 追加ターンの技も弱点を突いているはず");

        _battle.PlayMotion();

        Assert.IsFalse(_battle.IsSelecting, "3回目のアビリティ選択は始まらない");
        Assert.AreEqual(2, _battle.ActorAttackCount);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // ---- 追撃(2回目)がある技での兜の見方 ----

    // 追撃の技が自分に兜を付けるとき、弱点を突けば、2回目のモーションの後に追加ターンになる
    [Test]
    public async Task RunAsync_追撃の技が自分に兜を付け弱点を突くと2回目の後に追加ターンになる()
    {
        CreateWithFollowUpAbility(helmOnAbility: true);
        GiveGunner(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();

        _battle.PlayMotion(); // 1回目
        Assert.AreEqual(2, _battle.ActorAttackCount, "前提: 2回目が要求されているはず");
        Assert.IsFalse(_battle.IsSelecting, "2回目の前には追加ターンは始まらない");
        _battle.PlayMotion(); // 2回目

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 追撃の技が1回目で自分に付けた兜は、1回目が弱点を突かず2回目だけが弱点を突いたときも追加ターンにつながる(1回目の後に兜を見る)
    [Test]
    public async Task RunAsync_追撃の技が1回目で付けた兜は2回目だけ弱点を突いても追加ターンになる()
    {
        CreateWithFollowUpAbility(helmOnAbility: true);
        GiveGunner(_battle.Actor);
        _battle.Start();
        _battle.ConfirmAttack(); // 1回目の実行は弱点ではない
        Weak(_battle.Enemies[0]); // 2回目の実行は弱点

        _battle.PlayMotion(); // 1回目
        Assert.IsTrue(AnyWeakness(_battle.Requests[1]), "前提: 2回目は弱点を突いているはず");
        _battle.PlayMotion(); // 2回目

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // 1回目の後に兜が無ければ、2回目の実行の後に兜が付いても見直さず、弱点を突いていても追加ターンにならない
    [Test]
    public async Task RunAsync_追撃で1回目の後に兜が無ければ2回目の後に兜が付いても追加ターンにならない()
    {
        CreateWithFollowUpAbility(helmOnAbility: false);
        GiveGunner(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion(); // 1回目
        Assert.AreEqual(2, _battle.ActorAttackCount, "前提: 2回目が要求されているはず");
        _battle.GiveHelm(_battle.Actor); // 2回目の実行の後に兜を付ける

        _battle.PlayMotion(); // 2回目

        Assert.IsTrue(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 2回目の後には兜が付いている");
        Assert.IsFalse(_battle.IsSelecting);
        CollectionAssert.AreEqual(new[] { _battle.Actor }, _battle.Ended);

        await _battle.StopAsync();
    }

    // 1回目の後に兜があれば、2回目の前に兜が外れても1回目の後の結果を使い、弱点を突いていれば追加ターンになる
    [Test]
    public async Task RunAsync_追撃で1回目の後に兜があれば2回目の前に外れても追加ターンになる()
    {
        CreateWithFollowUpAbility(helmOnAbility: false);
        GiveGunner(_battle.Actor);
        var helm = _battle.GiveHelm(_battle.Actor);
        Weak(_battle.Enemies[0]);
        _battle.Start();
        _battle.ConfirmAttack();
        _battle.PlayMotion(); // 1回目
        Assert.AreEqual(2, _battle.ActorAttackCount, "前提: 2回目が要求されているはず");
        _battle.Manager.TryRemoveEffect(_battle.Actor.Id, helm);
        Assert.IsFalse(_battle.Manager.HasExtraTurnOnWeakness(_battle.Actor.Id), "前提: 兜が外れているはず");

        _battle.PlayMotion(); // 2回目

        Assert.IsTrue(_battle.IsSelecting);

        await _battle.StopAsync();
    }

    // ---- 部品 ----

    // 対象の火耐性を-0.5(弱点)にする
    static void Weak(CharacterStatus target) => WeaknessTestHelper.SetResistance(target, AttributeType.Fire, -0.5f);

    // 要求のヒットのうち、1つでも弱点を突いたものがあるか
    static bool AnyWeakness(AbilityMotionRequest request) => request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.IsWeakness);

    // 行動する側の技が、自分に三日月の兜を付ける(TriggeredBuffs)対戦を作る
    void CreateWithHelmAbility(ExtraTurnBattle.Options options = null)
    {
        options ??= new ExtraTurnBattle.Options();
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>(); // 破棄は ExtraTurnBattle が行う
        options.Ability = ability;
        _battle = ExtraTurnBattle.Create(options);
        ability.TriggeredBuffs = new BuffDataAsset[] { _battle.CreateHelm() };
    }

    // 憑依斬の形: 行動する側の火の技が、相手の loweredAttribute の耐性を0.25下げるデバフ(TriggeredDebuffs)と、自分への三日月の兜(TriggeredBuffs)の両方を持つ対戦を作る
    void CreateWithHyoizanAbility(AttributeType loweredAttribute)
    {
        var debuff = ScriptableObject.CreateInstance<AttributeResistanceDownDebuffDataAsset>();
        debuff.Name = "耐性ダウン（テスト用）";
        debuff.DurationTurns = 3;
        debuff.Frame = EffectFrame.None;
        debuff.Category = DebuffCategory.Other;
        debuff.Attribute = loweredAttribute;
        debuff.Amount = 0.25f;
        AbilityUseTestFixture.EnsureStatusEffectId(debuff);
        _created.Add(debuff);

        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>(); // 破棄は ExtraTurnBattle が行う
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Ability = ability });
        ability.TriggeredBuffs = new BuffDataAsset[] { _battle.CreateHelm() };
        ability.TriggeredDebuffs = new DebuffDataAsset[] { debuff };
    }

    // 行動する側の技が追撃(天性の銃使い相当のバフ中にもう一度発動)を持つ対戦を作る。helmOnAbility なら、その技が自分に兜も付ける
    void CreateWithFollowUpAbility(bool helmOnAbility)
    {
        var gunner = ScriptableObject.CreateInstance<BuffDataAsset>();
        gunner.Name = "天性の銃使い（テスト用）";
        gunner.DurationTurns = 5;
        gunner.Frame = EffectFrame.Silver;
        gunner.Category = BuffCategory.Other;
        AbilityUseTestFixture.EnsureStatusEffectId(gunner); // バフの判定はIdで行われるため採番する
        _created.Add(gunner);
        _gunner = gunner;

        var followUp = ScriptableObject.CreateInstance<FollowUpAbilityDataAsset>(); // 破棄は ExtraTurnBattle が行う
        followUp.RequiredBuff = gunner;
        followUp.MotionStateName = "AquaBullet";
        _battle = ExtraTurnBattle.Create(new ExtraTurnBattle.Options { Ability = followUp });
        if (helmOnAbility)
        {
            followUp.TriggeredBuffs = new BuffDataAsset[] { _battle.CreateHelm() };
        }
    }

    BuffDataAsset _gunner;

    void GiveGunner(CharacterStatus owner)
    {
        _battle.AssertParticipants(owner);
        Assert.IsTrue(_battle.Manager.TryApply(owner.Id, _gunner, owner), "前提: 追撃のバフが付かなかった");
    }
}
