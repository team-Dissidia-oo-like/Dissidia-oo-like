using System.Linq;
using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセットに、使用回数(MaxUses)と大地の魔力が仕様どおり設定されていることの検証。
// 根拠: Spec-Documents ticket/330 システム/アビリティ実行.md「使用回数」、設計判断/アビリティ実行.md D-206・D-207・D-211、
//   システム/状態効果/個別効果.md「次の1回を強めるバフ（大地の魔力）」
//   - 最大回数はNotionのアビリティDBの「使用可能回数」のとおり(疾風斬り6・水刃6・回転斬り5・サンダークレイモア3・アースクエイク7・薙ぎ払い12)
//   - EXのアビリティは無制限(MaxUses=0)。今の敵のアビリティはすべて無制限(0)のまま(D-206・D-207)
//   - 大地の魔力は NextAbilityBuffDataAsset で、倍率1.05・使用回数を減らさない・持続ターン2。魔導士のアースクエイクが自分に付ける
// アセットの読み込みのみで、書き換えは行わない。
public class AbilityAssets_UseCount_Test
{
    const string Root = "Assets/Project/Addressable/BattleData/";
    const string Players = Root + "Abilities/Players/";
    const string Enemies = Root + "Abilities/Enemies/";
    const string EarthPowerPath = Root + "Effects/Positive/SilverEffects/大地の魔力.asset";
    const string EarthquakePath = Players + "Mage/2-アースクエイク.asset";

    static AbilityDataAsset LoadAbility(string path) => AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path);

    // 回数制限のあるアビリティは、Notionの使用可能回数が最大回数として入っている
    [TestCase(Players + "Samurai/1-疾風斬り.asset", 6)]
    [TestCase(Players + "Samurai/2-水刃.asset", 6)]
    [TestCase(Players + "Knight/1-回転斬り.asset", 5)]
    [TestCase(Players + "Mage/1-サンダークレイモア.asset", 3)]
    [TestCase(Players + "Mage/2-アースクエイク.asset", 7)]
    [TestCase(Players + "Voltager/薙ぎ払い（可変）.asset", 12)]
    public void MaxUses_回数制限のあるアビリティはNotionの使用可能回数が入っている(string path, int expected)
    {
        var ability = LoadAbility(path);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(expected, ability.MaxUses);
    }

    // EXのアビリティは無制限(MaxUses=0)
    [TestCase(Players + "Samurai/EX-憑依斬.asset")]
    [TestCase(Players + "Samurai/EX-憑依斬（濡鳥）.asset")]
    [TestCase(Players + "Samurai/EX-憑依斬（青龍）.asset")]
    [TestCase(Players + "Knight/EX-サイクロン.asset")]
    [TestCase(Players + "Mage/EX-メテオ.asset")]
    [TestCase(Players + "HealMage/EX-聖なる祈り.asset")]
    [TestCase(Players + "Thief/EX-ミラージュスワップ.asset")]
    [TestCase(Players + "Voltager/EX-グラビティ.asset")]
    public void MaxUses_EXのアビリティは無制限(string path)
    {
        var ability = LoadAbility(path);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(0, ability.MaxUses);
    }

    // 敵のアビリティはすべて無制限(0)のまま(敵の技を数える仕様がまだ無いため。D-206)
    [Test]
    public void MaxUses_敵のアビリティはすべて無制限()
    {
        var guids = AssetDatabase.FindAssets("t:AbilityDataAsset", new[] { Enemies.TrimEnd('/') });
        Assert.IsNotEmpty(guids, "敵のアビリティが見つからないとこのテストの意味がないため");

        var limited = guids
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(LoadAbility)
            .Where(a => a.MaxUses != 0)
            .Select(a => a.Name)
            .ToList();

        CollectionAssert.IsEmpty(limited, "回数制限が付いている敵のアビリティがある");
    }

    // 大地の魔力は NextAbilityBuffDataAsset で、ダメージ1.05倍
    [Test]
    public void 大地の魔力のダメージ倍率は1_05()
    {
        var buff = AssetDatabase.LoadAssetAtPath<NextAbilityBuffDataAsset>(EarthPowerPath);
        Assert.IsNotNull(buff, "NextAbilityBuffDataAssetとして読み込めないとこのテストの意味がないため");

        Assert.AreEqual(1.05f, buff.DamageMultiplier, 0.0001f);
    }

    // 大地の魔力は使用回数を減らさない(SkipUseCost)
    [Test]
    public void 大地の魔力は使用回数を減らさない()
    {
        var buff = AssetDatabase.LoadAssetAtPath<NextAbilityBuffDataAsset>(EarthPowerPath);
        Assert.IsNotNull(buff, "NextAbilityBuffDataAssetとして読み込めないとこのテストの意味がないため");

        Assert.IsTrue(buff.SkipUseCost);
    }

    // 大地の魔力の持続ターンは、付けた手番の終わりで切れないよう2(D-211)
    [Test]
    public void 大地の魔力の持続ターンは2()
    {
        var buff = AssetDatabase.LoadAssetAtPath<NextAbilityBuffDataAsset>(EarthPowerPath);
        Assert.IsNotNull(buff, "NextAbilityBuffDataAssetとして読み込めないとこのテストの意味がないため");

        Assert.AreEqual(2, buff.DurationTurns);
    }

    // アースクエイクは大地の魔力を自分(使った本人)に付ける
    [Test]
    public void アースクエイクは大地の魔力を使った本人に付ける()
    {
        var earthquake = LoadAbility(EarthquakePath);
        var buff = AssetDatabase.LoadAssetAtPath<NextAbilityBuffDataAsset>(EarthPowerPath);
        Assert.IsNotNull(earthquake, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(buff, "アセットが読み込めないとこのテストの意味がないため");

        CollectionAssert.Contains(earthquake.TriggeredBuffs, buff);
        Assert.AreEqual(BuffRecipient.Self, earthquake.TriggeredBuffRecipient);
    }
}
