using System.Linq;
using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセット「濡鳥の怨念」「青龍の威圧」が、設計書どおりの値の HyoizanDebuffDataAsset になっていることを検証する。
// アセットの読み込みのみで、書き換えは行わない(付与・解除はテスト用のキャラに対して行い、アセットの値は触らない)。
// 根拠: Spec-Documents システム/状態効果/憑依斬のデバフ.md(ゲームとしての仕様の表。銀枠・持続4ターン)、
//       設計判断/状態効果/個別効果.md D-246(既存の2アセットはスクリプトをこのクラスに差し替え、競合デバフの設定はそのまま残る)・D-247(水0.125・風0.25)
// 設計書から決めきれず、こう仮定した点:
// - 耐性を下げる属性と値は、フィールド名に依存しないよう、実アセットを StatusEffectManager でテスト用のキャラに付けて耐性の変化で確かめる
public class HyoizanDebuffAssetData_Test
{
    const string NurebaPath = "Assets/Project/Addressable/BattleData/Effects/Negative/SilverEffects/濡鳥の怨念.asset";
    const string SeiryuPath = "Assets/Project/Addressable/BattleData/Effects/Negative/SilverEffects/青龍の威圧.asset";

    static readonly AttributeType[] AllAttributes =
    {
        AttributeType.None, AttributeType.Fire, AttributeType.Water, AttributeType.Thunder,
        AttributeType.Wind, AttributeType.Earth, AttributeType.Light, AttributeType.Dark,
    };

    static StatusEffectDataAsset Load(string path) => AssetDatabase.LoadAssetAtPath<StatusEffectDataAsset>(path);

    // 2つのアセットがどちらも HyoizanDebuffDataAsset である(スクリプトが差し替わっている)
    [TestCase(NurebaPath)]
    [TestCase(SeiryuPath)]
    public void アセットはHyoizanDebuffDataAssetである(string path)
    {
        Assert.IsInstanceOf<HyoizanDebuffDataAsset>(Load(path));
    }

    // 2つのアセットは銀枠・持続4ターン
    [TestCase(NurebaPath)]
    [TestCase(SeiryuPath)]
    public void アセットは銀枠で持続4ターン(string path)
    {
        var asset = Load(path);

        Assert.AreEqual(EffectFrame.Silver, asset.Frame, "枠");
        Assert.AreEqual(4, asset.DurationTurns, "持続ターン");
    }

    // 濡鳥の怨念の競合デバフは青龍の威圧のまま残っている
    [Test]
    public void 濡鳥の怨念の競合相手は青龍の威圧である()
    {
        var nureba = Load(NurebaPath) as MutuallyExclusiveDebuffDataAsset;

        Assert.AreSame(Load(SeiryuPath), nureba?.ConflictingDebuff);
    }

    // 青龍の威圧の競合デバフは濡鳥の怨念のまま残っている
    [Test]
    public void 青龍の威圧の競合相手は濡鳥の怨念である()
    {
        var seiryu = Load(SeiryuPath) as MutuallyExclusiveDebuffDataAsset;

        Assert.AreSame(Load(NurebaPath), seiryu?.ConflictingDebuff);
    }

    // 濡鳥の怨念の与ダメージ倍率は0.97(3%減)
    [Test]
    public void 濡鳥の怨念の与ダメージ倍率は0点97()
    {
        Assert.AreEqual(0.97f, Load(NurebaPath).DamageDealtMultiplier, 0.00001f);
    }

    // 濡鳥の怨念は被ダメージを変えない(倍率1)
    [Test]
    public void 濡鳥の怨念の被ダメージ倍率は1()
    {
        Assert.AreEqual(1f, Load(NurebaPath).DamageTakenMultiplier, 0.00001f);
    }

    // 青龍の威圧の与ダメージ倍率は0.97(3%減)
    [Test]
    public void 青龍の威圧の与ダメージ倍率は0点97()
    {
        Assert.AreEqual(0.97f, Load(SeiryuPath).DamageDealtMultiplier, 0.00001f);
    }

    // 青龍の威圧の被ダメージ倍率は1.02(2%増)
    [Test]
    public void 青龍の威圧の被ダメージ倍率は1点02()
    {
        Assert.AreEqual(1.02f, Load(SeiryuPath).DamageTakenMultiplier, 0.00001f);
    }

    // 濡鳥の怨念を耐性0のキャラに付けると、水だけが0.125下がる(他の属性は0のまま)
    [TestCaseSource(nameof(AllAttributes))]
    public void 濡鳥の怨念は水耐性だけを0点125下げる(AttributeType attribute)
    {
        using var f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var target = f.Enemies[0];

        f.Manager.TryApply(target.Id, Load(NurebaPath), f.Players[0]);

        var expected = attribute == AttributeType.Water ? -0.125f : 0f;
        Assert.AreEqual(expected, target.GetAttributeResistance(attribute), 0.00001f);
    }

    // 青龍の威圧を耐性0のキャラに付けると、風だけが0.25下がる(他の属性は0のまま)
    [TestCaseSource(nameof(AllAttributes))]
    public void 青龍の威圧は風耐性だけを0点25下げる(AttributeType attribute)
    {
        using var f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var target = f.Enemies[0];

        f.Manager.TryApply(target.Id, Load(SeiryuPath), f.Players[0]);

        var expected = attribute == AttributeType.Wind ? -0.25f : 0f;
        Assert.AreEqual(expected, target.GetAttributeResistance(attribute), 0.00001f);
    }

    // 実アセット同士で、片方を付けた後にもう片方を付けると、後から付けた方だけが残る(両方の順番で)
    [TestCase(NurebaPath, SeiryuPath)]
    [TestCase(SeiryuPath, NurebaPath)]
    public void 片方の後にもう片方を付けると後から付けた方だけが残る(string firstPath, string laterPath)
    {
        using var f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var target = f.Enemies[0];
        var later = Load(laterPath);
        f.Manager.TryApply(target.Id, Load(firstPath), f.Players[0]);

        f.Manager.TryApply(target.Id, later, f.Players[0]);

        CollectionAssert.AreEqual(
            new[] { later },
            f.Manager.GetActiveEffects(target.Id).Select(e => e.Asset).ToList());
    }
}
