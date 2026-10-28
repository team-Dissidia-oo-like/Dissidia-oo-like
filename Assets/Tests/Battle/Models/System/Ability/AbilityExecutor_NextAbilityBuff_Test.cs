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

    // 大地の魔力が付いていると、1発のダメージが1.05倍になる(100 → 105)
    [Test]
    public void Execute_大地の魔力が付いているとダメージが1_05倍になる()
    {
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.AreEqual(105, _f.Damage());
    }

    // 付いていなければ等倍(100)。倍率の検証が空振りしていないことの対照
    [Test]
    public void Execute_大地の魔力が付いていなければ等倍()
    {
        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.AreEqual(100, _f.Damage());
    }

    // 倍率はアセットのDamageMultiplierを読む(2.0にすれば2倍。1.05固定の決め打ちではない)
    [Test]
    public void Execute_倍率はアセットの値を読む()
    {
        var doubled = CreateEarthPower(multiplier: 2f);
        _f.Apply(_f.User, doubled);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.AreEqual(200, _f.Damage());
    }

    // 倍率は守備を引いた後の値に掛かる: (Power0 + Attack100 - Defense40) = 60 → 63。守備を引く前に掛ける(105-40=65)ではない
    [Test]
    public void Execute_倍率は守備を引いた後のダメージに掛かる()
    {
        _f.Dispose();
        _f = new AbilityUseTestFixture(attack: 100f, defense: 40f);
        _earth = CreateEarthPower();
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.AreEqual(63, _f.Damage());
    }

    // 倍率は威力(Power)には掛からない: Power10・Attack90・Defense40 = 60 → 63。Powerだけに掛ける(10.5+90-40=60.5)ではない
    [Test]
    public void Execute_倍率は威力ではなく最終ダメージに掛かる()
    {
        _f.Dispose();
        _f = new AbilityUseTestFixture(attack: 90f, defense: 40f);
        _earth = CreateEarthPower();
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3, power: 10f));

        Assert.AreEqual(63, _f.Damage());
    }

    // 倍率は属性耐性(20%)を掛けた後のダメージに掛かる: 100 × 0.8 = 80 → 84
    [Test]
    public void Execute_倍率は耐性を掛けた後のダメージに掛かる()
    {
        _f.Enemies[0].AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.2f });
        var ability = _f.CreateAbility("ファイア", maxUses: 3);
        ability.Attribute = AttributeType.Fire;
        _f.Apply(_f.User, _earth);

        _f.Execute(ability);

        Assert.AreEqual(84, _f.Damage());
    }

    // 複数ヒットのアビリティでは、全ヒットのダメージに倍率が掛かる(3ヒットとも105)
    [Test]
    public void Execute_複数ヒットの全ヒットに倍率が掛かる()
    {
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("連続斬り", maxUses: 5, attackCount: 3));

        Assert.AreEqual(3, _f.Received.Value.Hits.Count);
        Assert.IsTrue(_f.Received.Value.Hits.All(h => h.TargetDamages[0].Damage == 105));
    }

    // 全体攻撃では、当たる敵全員のダメージに倍率が掛かる
    [Test]
    public void Execute_全体攻撃の全対象に倍率が掛かる()
    {
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("薙ぎ払い", maxUses: 12, target: AbilityTarget.All));

        var damages = _f.Received.Value.Hits[0].TargetDamages;
        Assert.AreEqual(2, damages.Count);
        Assert.IsTrue(damages.All(d => d.Damage == 105));
    }

    // 回復アビリティの回復量には倍率が掛からない(Attack100 → 100のまま)
    [Test]
    public void Execute_回復量には倍率が掛からない()
    {
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("癒しの風", maxUses: 3, target: AbilityTarget.AllAlly, effectType: AbilityEffectType.Heal));

        Assert.IsTrue(_f.Received.Value.Hits[0].TargetDamages.All(t => t.IsHeal && t.Damage == 100));
    }

    // 使用者本人のバフだけが読まれる。味方に大地の魔力が付いていても、使用者のダメージは等倍
    [Test]
    public void Execute_味方に付いている大地の魔力は使用者に効かない()
    {
        _f.Apply(_f.Ally, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3));

        Assert.AreEqual(100, _f.Damage());
        Assert.IsTrue(_f.HasEffect(_f.Ally, _earth), "味方の大地の魔力は解除されない");
    }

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

    // 免除(SkipUseCost)と倍率(DamageMultiplier)は独立: 免除なしのバフなら、倍率は掛かるが回数は減る
    [Test]
    public void Execute_SkipUseCostがfalseなら倍率は掛かるが回数は減る()
    {
        var noSkip = CreateEarthPower(skipUseCost: false);
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.Apply(_f.User, noSkip);

        _f.Execute(ability);

        Assert.AreEqual(105, _f.Damage());
        Assert.AreEqual(2, _f.Remaining(ability));
    }

    // 倍率1.0・免除ありのバフなら、ダメージは等倍で回数だけ減らない
    [Test]
    public void Execute_倍率1で免除ありなら等倍で回数だけ減らない()
    {
        var skipOnly = CreateEarthPower(multiplier: 1f);
        var ability = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.Apply(_f.User, skipOnly);

        _f.Execute(ability);

        Assert.AreEqual(100, _f.Damage());
        Assert.AreEqual(3, _f.Remaining(ability));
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

    // EX(無制限)のアビリティを使っても解除される(EXを使っても残す、ではない。D-209)。倍率は掛かる
    [Test]
    public void Execute_EXを使っても大地の魔力は解除される()
    {
        var ex = _f.CreateAbility("メテオ", maxUses: 0);
        _f.Apply(_f.User, _earth);

        _f.Execute(ex);

        Assert.IsFalse(_f.HasEffect(_f.User, _earth));
        Assert.AreEqual(105, _f.Damage());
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

    // AbilityUseManagerを渡さないExecuteでは、倍率も解除も働かない(ダメージは等倍で、大地の魔力は付いたまま)
    [Test]
    public void Execute_AbilityUseManagerを渡さなければ倍率も解除も働かない()
    {
        _f.Apply(_f.User, _earth);

        _f.Execute(_f.CreateAbility("サンダークレイモア", maxUses: 3), passUseManager: false);

        Assert.AreEqual(100, _f.Damage());
        Assert.IsTrue(_f.HasEffect(_f.User, _earth));
    }

    // ---- 自分で付ける大地の魔力(アースクエイク) ----

    // 大地の魔力を自分に付けるアビリティを使っても、その直後に自分で解除しない(付与より前に確認するため)
    [Test]
    public void Execute_自分で付けた大地の魔力はそのアビリティでは解除されない()
    {
        var earthquake = CreateEarthquake(maxUses: 7);

        _f.Execute(earthquake);

        Assert.IsTrue(_f.HasEffect(_f.User, _earth));
    }

    // 大地の魔力が付いていない状態で使うアースクエイク自身は、回数が通常どおり減り、ダメージは等倍
    [Test]
    public void Execute_大地の魔力が無い状態のアースクエイクは回数が減りダメージは等倍()
    {
        var earthquake = CreateEarthquake(maxUses: 7);

        _f.Execute(earthquake);

        Assert.AreEqual(6, _f.Remaining(earthquake));
        Assert.AreEqual(100, _f.Damage());
    }

    // 付けた大地の魔力は、次に使う別のアビリティで効く(回数を減らさず1.05倍になり、解除される)
    [Test]
    public void Execute_アースクエイクの次に使うアビリティで大地の魔力が効く()
    {
        var earthquake = CreateEarthquake(maxUses: 7);
        var next = _f.CreateAbility("サンダークレイモア", maxUses: 3);
        _f.Execute(earthquake);

        _f.Execute(next);

        Assert.AreEqual(105, _f.Damage());
        Assert.AreEqual(3, _f.Remaining(next));
        Assert.IsFalse(_f.HasEffect(_f.User, _earth));
    }

    // アースクエイクを続けて使うと、前の大地の魔力はこの使用で使われて外れ(回数は減らず1.05倍)、新しいものが付き直す
    [Test]
    public void Execute_アースクエイクを続けて使うと前のが使われて新しいのが付く()
    {
        var earthquake = CreateEarthquake(maxUses: 7);
        _f.Execute(earthquake);
        Assert.AreEqual(6, _f.Remaining(earthquake), "事前条件として1回目は通常どおり減っていること");
        var previous = _f.StatusEffectManager.GetActiveEffects(_f.User.Id).Single(e => e.Asset == _earth);
        previous.RemainingTurns = 1;

        _f.Execute(earthquake);

        Assert.AreEqual(6, _f.Remaining(earthquake), "2回目は前の大地の魔力で免除される");
        Assert.AreEqual(105, _f.Damage(), "2回目は前の大地の魔力で1.05倍になる");
        var current = _f.StatusEffectManager.GetActiveEffects(_f.User.Id).Where(e => e.Asset == _earth).ToList();
        Assert.AreEqual(1, current.Count, "大地の魔力は1つだけ付いている");
        Assert.AreNotSame(previous, current[0], "前のものではなく付き直した新しいもの");
        Assert.AreEqual(2, current[0].RemainingTurns, "付き直したので持続ターンは2に戻っている");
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
