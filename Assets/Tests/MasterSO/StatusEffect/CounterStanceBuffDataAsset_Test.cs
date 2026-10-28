using NUnit.Framework;
using UnityEditor;

// 反撃の構え(CounterStanceBuffDataAsset)の実アセットの設定と、軽減の性質を引き継いでいることの検証。
// 根拠: Spec-Documents(ticket/333、PR #79) システム/状態効果/個別効果.md(CounterStanceBuffDataAsset: DamageReductionBuffDataAsset の派生で、
//       反撃のアビリティを指す欄を持つ。反撃の構えは軽減0.05・解除しない・持続5ターン。反撃のアビリティは威力0・攻撃回数1・近接物理・無属性・対象Single・KaitenGiri)、
//       設計判断/状態効果/個別効果.md D-233、システム/アビリティ実行.md「反撃の中身」(名前は反撃)
// 実アセットは読み込むだけで書き換えない。実アセットの場所は、ticket-310で作られた「反撃の構え.asset」のまま(派生型に差し替わる想定)。
// 設計書から決めきれず、こう仮定した点:
// - 反撃のアビリティ欄の名前は設計書に無いので、CounterAssets 経由(AbilityDataAsset型のpublicフィールドを探す)で読む
// - 反撃のアビリティのアセットの置き場所も設計書に無いので、反撃の構えの欄から辿る
public class CounterStanceBuffDataAsset_Test
{
    const string CounterStancePath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/反撃の構え.asset";
    const string FocusPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/気合.asset";

    static CounterStanceBuffDataAsset LoadStance()
    {
        var asset = AssetDatabase.LoadAssetAtPath<StatusEffectDataAsset>(CounterStancePath);
        Assert.IsNotNull(asset, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsInstanceOf<CounterStanceBuffDataAsset>(asset, "反撃の構えのアセットが CounterStanceBuffDataAsset になっていない");
        return (CounterStanceBuffDataAsset)asset;
    }

    static AbilityDataAsset LoadCounterAbility()
    {
        var ability = CounterAssets.GetCounterAbility(LoadStance());
        Assert.IsNotNull(ability, "反撃の構えに反撃のアビリティが設定されていない");
        return ability;
    }

    // ---- 反撃の構え本体(軽減の設定は従来どおり) ----

    // 反撃の構えは、軽減の割合5%・1ヒットで解除しない・持続5ターンのまま
    [Test]
    public void 反撃の構えは軽減5パーセントで解除されず持続5ターン()
    {
        var stance = LoadStance();

        Assert.AreEqual(0.05f, stance.Rate, 0.0001f);
        Assert.IsFalse(stance.ConsumedByHit);
        Assert.AreEqual(5, stance.DurationTurns);
    }

    // 軽減の性質を引き継いでいる: 受けるダメージの倍率0.95・ヒットでは解除されない
    [Test]
    public void 反撃の構えはDamageReductionBuffDataAssetとして軽減を返す()
    {
        var stance = LoadStance();

        Assert.IsInstanceOf<DamageReductionBuffDataAsset>(stance);
        Assert.AreEqual(0.95f, stance.DamageTakenMultiplier, 0.0001f);
        Assert.IsFalse(stance.IsConsumedByHit);
    }

    // ---- 反撃のアビリティ ----

    // 反撃のアビリティは、威力0・攻撃回数1・近接物理・無属性・対象Single・ダメージ
    [Test]
    public void 反撃のアビリティは威力0で1ヒットの近接物理で無属性の単体攻撃()
    {
        var ability = LoadCounterAbility();

        Assert.AreEqual(0f, ability.Power);
        Assert.AreEqual(1, ability.AttackCount);
        Assert.AreEqual(AttackType.Melee, ability.AttackType);
        Assert.AreEqual(AttributeType.None, ability.Attribute);
        Assert.AreEqual(AbilityTarget.Single, ability.Target);
        Assert.AreEqual(AbilityEffectType.Damage, ability.EffectType);
    }

    // 反撃のアビリティの名前は「反撃」、使うステートは回転斬りの KaitenGiri
    [Test]
    public void 反撃のアビリティの名前は反撃でステートはKaitenGiri()
    {
        var ability = LoadCounterAbility();

        Assert.AreEqual("反撃", ability.Name);
        Assert.AreEqual("KaitenGiri", ability.MotionStateName);
    }

    // 反撃のアビリティは、バフ・デバフの付与を持たない
    [Test]
    public void 反撃のアビリティはバフもデバフも付与しない()
    {
        var ability = LoadCounterAbility();

        Assert.AreEqual(0, (ability.TriggeredBuffs ?? System.Array.Empty<BuffDataAsset>()).Length);
        Assert.AreEqual(0, (ability.TriggeredDebuffs ?? System.Array.Empty<DebuffDataAsset>()).Length);
    }

    // 実アセットの反撃の構えを StatusEffectManager に付けると、FindCounterAbility が設定された反撃のアビリティを返す(フックの上書きの配線)
    [Test]
    public void 実アセットの構えを付けるとFindCounterAbilityが反撃のアビリティを返す()
    {
        var stance = LoadStance();
        var expected = LoadCounterAbility();
        using var f = CounterBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var owner = f.Players[0];
        f.Inner.AssertParticipants(owner);

        Assert.IsTrue(f.Manager.TryApply(owner.Id, stance, owner));

        Assert.AreSame(expected, f.Manager.FindCounterAbility(owner.Id));
    }

    // 実アセットの気合は反撃を持たない(気合を付けても FindCounterAbility は null)
    [Test]
    public void 実アセットの気合は反撃を持たない()
    {
        var focus = AssetDatabase.LoadAssetAtPath<StatusEffectDataAsset>(FocusPath);
        Assert.IsNotNull(focus, "アセットが読み込めないとこのテストの意味がないため");
        using var f = CounterBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var owner = f.Players[0];
        f.Inner.AssertParticipants(owner);

        Assert.IsTrue(f.Manager.TryApply(owner.Id, focus, owner));

        Assert.IsNull(f.Manager.FindCounterAbility(owner.Id));
    }
}
