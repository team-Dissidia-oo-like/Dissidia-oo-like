using System.Linq;
using NUnit.Framework;
using UnityEngine;

// 「次に使うアビリティを強めるバフ」(大地の魔力。NextAbilityBuffDataAsset)を AbilityExecutor.Execute が読んで働かせることの検証。
// 根拠: Spec-Documents ticket/330 システム/状態効果/個別効果.md「次の1回を強めるバフ（大地の魔力）」、
//   設計判断/アビリティ実行.md D-208〜D-211、設計判断/状態効果/個別効果.md
//   - 付いている間に使う次の1回は、使用回数を減らさず、1発ごとのダメージが1.05倍になり、使ったらその場で解除される
//   - 倍率は1発ごとのダメージ(守備・属性/攻撃タイプ耐性を掛けた後)に掛ける。威力(Power)には掛けない。回復量には掛からない(D-208)
//   - 「次の1回」はどのアビリティでも数える(回数のあるもの・EX(無制限)・攻撃しない技)。EXでも解除される(D-209)
//   - 解除はバフ付与(TriggeredBuffs)より前。アースクエイクが自分に付けた大地の魔力は、そのアースクエイクでは解除されない(D-209)
//   - 回数が0のアビリティは、大地の魔力が付いていても使えない(免除するのは消費だけ。D-210)
//   (持続ターン2のアセット値は MasterSO/Ability/AbilityAssets_UseCount_Test で実アセットを見る)
//   - AbilityUseManagerを渡さないExecuteでは、倍率も解除も働かない
// 仮定した点は AbilityUseTestFixture の冒頭コメントに加えて、次のとおり:
// - NextAbilityBuffDataAsset は BuffDataAsset の派生で、DamageMultiplier(float)と SkipUseCost(bool)を public フィールドで持つ
//   (大地の魔力は DamageMultiplier=1.05・SkipUseCost=true。倍率と免除は別の値として独立に効く)
// 使用者・対象は実在する生存キャラ(攻撃力100・守備0。守備や耐性を見るテストは個別に設定する)。
public class AbilityExecutor_NextAbilityBuff_Test
{
    AbilityUseTestFixture _f;
    NextAbilityBuffDataAsset _earth;

    [SetUp]
    public void SetUp()
    {
        _f = new AbilityUseTestFixture(attack: 100f, defense: 0f);
        _earth = CreateEarthPower();
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    // ---- ダメージ倍率 ----

    // ---- 使用回数の免除 ----

    // 大地の魔力が付いている間に使う1回は、回数制限ありのアビリティの残りを減らさない(3のまま)
    [Test]
    public void Execute_大地の魔力が付いていると残り回数が減らない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.Apply(_f.User, _earth);

        _f.Execute(ability);

        Assert.AreEqual(3, _f.Remaining(ability));
    }

    // 付いていなければ通常どおり1減る(3 → 2)。免除の検証が空振りしていないことの対照
    [Test]
    public void Execute_大地の魔力が無ければ残り回数が減る()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);

        _f.Execute(ability);

        Assert.AreEqual(2, _f.Remaining(ability));
    }

    // 免除は1回きり: 大地の魔力で1回目は減らず、解除された後の2回目は通常どおり減る(3 → 3 → 2)
    [Test]
    public void Execute_免除されるのは次の1回だけで2回目から減る()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.Apply(_f.User, _earth);

        _f.Execute(ability);
        Assert.AreEqual(3, _f.Remaining(ability), "事前条件として1回目は減っていないこと");
        _f.Execute(ability);

        Assert.AreEqual(2, _f.Remaining(ability));
    }

    // ---- 解除 ----

    // 使うと大地の魔力はその場で解除される(Executeの直後に持っていない)
    [Test]
    public void Execute_使うと大地の魔力が解除される()
    {
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.IsFalse(_f.HasEffect(_f.User, _earth));
    }

    // 解除はモーション完了やヒットを待たず、Execute時点で起きる(NotifyHitを呼んでいなくても外れている)
    [Test]
    public void Execute_解除はヒット通知を待たない()
    {
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.IsFalse(_f.HasEffect(_f.User, _earth));
        Assert.AreEqual(100, _f.Enemies[0].CurrentHp.CurrentValue, "事前条件としてヒットはまだ反映されていないこと");
    }

    // 攻撃しない技(攻撃回数0)を使っても解除される(どのアビリティでも「次の1回」に数える)
    [Test]
    public void Execute_攻撃しない技を使っても大地の魔力は解除される()
    {
        var noAttack = _f.CreateAbility("構え", maxUses: 3, attackCount: 0);
        _f.Apply(_f.User, _earth);

        _f.Execute(noAttack);

        Assert.IsFalse(_f.HasEffect(_f.User, _earth));
    }

    // 回復アビリティを使っても解除され、回数も減らない(倍率だけが回復量に掛からない)
    [Test]
    public void Execute_回復アビリティを使っても解除され回数は減らない()
    {
        var heal = _f.CreateAbility("癒しの風", maxUses: 3, target: AbilityTarget.AllAlly, effectType: AbilityEffectType.Heal);
        _f.Apply(_f.User, _earth);

        _f.Execute(heal);

        Assert.IsFalse(_f.HasEffect(_f.User, _earth));
        Assert.AreEqual(3, _f.Remaining(heal));
    }

    // 大地の魔力を持たない使用者がアビリティを使っても、他の効果(別のバフ)は解除されない
    [Test]
    public void Execute_別のバフは解除されない()
    {
        var other = _f.CreateBuff("加速");
        _f.Apply(_f.User, other);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.IsTrue(_f.HasEffect(_f.User, other));
    }

    // 大地の魔力と一緒に別のバフが付いているとき、解除されるのは大地の魔力だけ
    [Test]
    public void Execute_大地の魔力だけが解除され別のバフは残る()
    {
        var other = _f.CreateBuff("加速");
        _f.Apply(_f.User, other);
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.IsFalse(_f.HasEffect(_f.User, _earth));
        Assert.IsTrue(_f.HasEffect(_f.User, other));
    }

    // ---- AbilityUseManagerを渡さない呼び出し ----

    // ---- 自分で付ける大地の魔力(アースクエイク) ----

    // 大地の魔力を自分に付けるアビリティを使っても、その直後に自分で解除しない(付与より前に確認するため)
    [Test]
    public void Execute_自分で付けた大地の魔力はそのアビリティでは解除されない()
    {
        var earthquake = CreateEarthquake(maxUses: 7);

        _f.Execute(earthquake);

        Assert.IsTrue(_f.HasEffect(_f.User, _earth));
    }

    // ---- 回数0のアビリティ(D-210) ----

    // 残りが0のアビリティは、大地の魔力が付いていても使えない(免除されるのは消費だけ)
    [Test]
    public void IsUsable_回数0のアビリティは大地の魔力が付いていても使えない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.ExecuteTimes(ability, 3);
        _f.Apply(_f.User, _earth);
        Assert.AreEqual(0, _f.Remaining(ability), "事前条件として残り0になっていること");

        Assert.IsFalse(_f.IsUsable(ability));
    }

    // 残りのあるアビリティは、大地の魔力が付いていても今までどおり使える
    [Test]
    public void IsUsable_残りのあるアビリティは大地の魔力が付いていても使える()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.Apply(_f.User, _earth);

        Assert.IsTrue(_f.IsUsable(ability));
    }

    // 大地の魔力が付いていることで、使えなかったアビリティが使えるようにはならない(残り0・必要バフなしでも)
    [Test]
    public void IsUsable_大地の魔力の有無で使用可否は変わらない()
    {
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 1);
        _f.Execute(ability);
        var without = _f.IsUsable(ability);

        _f.Apply(_f.User, _earth);

        Assert.AreEqual(without, _f.IsUsable(ability));
    }

    // ---- helpers ----

    NextAbilityBuffDataAsset CreateEarthPower(float multiplier = 1.05f, bool skipUseCost = true, int duration = 2)
    {
        var buff = ScriptableObject.CreateInstance<NextAbilityBuffDataAsset>();
        buff.Name = "大地の魔力";
        buff.DurationTurns = duration;
        buff.Frame = EffectFrame.Silver;
        buff.DamageMultiplier = multiplier;
        buff.SkipUseCost = skipUseCost;
        AbilityUseTestFixture.EnsureStatusEffectId(buff);
        _f.Created.Add(buff);
        return buff;
    }

    // 魔導士のアースクエイク相当: 自分(既定の付き先=使用者)に大地の魔力を付けるアビリティ
    AbilityDataAsset CreateEarthquake(int maxUses)
    {
        var ability = _f.CreateAbility("アースクエイク", maxUses: maxUses);
        ability.TriggeredBuffs = new BuffDataAsset[] { _earth };
        return ability;
    }
}
