using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセットに、変化後の表示名(EnhancedName)が仕様どおり設定されていることを検証する(ticket-265)。
// 仕様: 疾風斬りは青龍の加護中「疾風斬り+」、水刃は濡烏の加護中「水刃+」。
// 薙ぎ払い（可変）はV1=変化なし/V2〜「+」/V5〜「++」/V8〜「+++」/V10「++++」、
// 連続切り（可変）はV1=変化なし/V2〜「+」/V6〜「++」/V10「+++」(攻撃回数が土台より増えた段階から「+」を増やす)。
// アセットの読み込みのみで、書き換えは行わない。
public class EnhancedNameAssetData_Test
{
    const string ShippuGiriPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Samurai/1-疾風斬り.asset";
    const string SuijinPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Samurai/2-水刃.asset";
    const string NagiharaiPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Voltager/薙ぎ払い（可変）.asset";
    const string RenzokugiriPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Voltager/連続切り（可変）.asset";
    const string SeiryuPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/青龍の加護.asset";
    const string NurebaPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/濡烏の加護.asset";

    static AbilityDataAsset LoadAbility(string path) => AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path);
    static BuffDataAsset LoadBuff(string path) => AssetDatabase.LoadAssetAtPath<BuffDataAsset>(path);

    // 疾風斬りは、青龍の加護中は「疾風斬り+」、濡烏の加護だけ・加護なしでは変化なし(null)
    [TestCase(SeiryuPath, "疾風斬り+")]
    [TestCase(NurebaPath, null)]
    [TestCase(null, null)]
    public void 疾風斬りは青龍の加護中だけ疾風斬りプラスになる(string selfBuffPath, string expected)
    {
        var ability = LoadAbility(ShippuGiriPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(expected, ability.ResolveEnhancedName(ContextWithBuff(selfBuffPath)));
    }

    // 水刃は、濡烏の加護中は「水刃+」、青龍の加護だけ・加護なしでは変化なし(null)
    [TestCase(NurebaPath, "水刃+")]
    [TestCase(SeiryuPath, null)]
    [TestCase(null, null)]
    public void 水刃は濡烏の加護中だけ水刃プラスになる(string selfBuffPath, string expected)
    {
        var ability = LoadAbility(SuijinPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(expected, ability.ResolveEnhancedName(ContextWithBuff(selfBuffPath)));
    }

    // 薙ぎ払い（可変）は、ボルテージの各段階の境界で仕様どおりの表示名になる(V1は変化なし)
    [TestCase(1, null)]
    [TestCase(2, "薙ぎ払い（可変）+")]
    [TestCase(4, "薙ぎ払い（可変）+")]
    [TestCase(5, "薙ぎ払い（可変）++")]
    [TestCase(7, "薙ぎ払い（可変）++")]
    [TestCase(8, "薙ぎ払い（可変）+++")]
    [TestCase(9, "薙ぎ払い（可変）+++")]
    [TestCase(10, "薙ぎ払い（可変）++++")]
    public void 薙ぎ払い可変はボルテージの段階に応じた表示名になる(int voltage, string expected)
    {
        var ability = LoadAbility(NagiharaiPath) as VoltageTieredAbilityDataAsset;
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(expected, ability.ResolveEnhancedName(new FakeAbilityContext(new FakeBuffState(), ability.Voltage, voltage)));
    }

    // 連続切り（可変）は、ボルテージの各段階の境界で仕様どおりの表示名になる(V1は変化なし)
    [TestCase(1, null)]
    [TestCase(2, "連続切り（可変）+")]
    [TestCase(5, "連続切り（可変）+")]
    [TestCase(6, "連続切り（可変）++")]
    [TestCase(9, "連続切り（可変）++")]
    [TestCase(10, "連続切り（可変）+++")]
    public void 連続切り可変はボルテージの段階に応じた表示名になる(int voltage, string expected)
    {
        var ability = LoadAbility(RenzokugiriPath) as VoltageTieredAbilityDataAsset;
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.AreEqual(expected, ability.ResolveEnhancedName(new FakeAbilityContext(new FakeBuffState(), ability.Voltage, voltage)));
    }

    static FakeAbilityContext ContextWithBuff(string buffPath)
    {
        var self = buffPath == null ? new FakeBuffState() : new FakeBuffState(LoadBuff(buffPath));
        return new FakeAbilityContext(self, null, 0);
    }

    class FakeBuffState : ICharacterBuffState
    {
        readonly HashSet<string> _buffIds = new();

        public FakeBuffState(params BuffDataAsset[] buffs)
        {
            foreach (var buff in buffs)
            {
                _buffIds.Add(buff.Id);
            }
        }

        public bool HasBuff(string buffId) => _buffIds.Contains(buffId);
        public bool HasDebuff(string debuffId) => false;
        public int BuffCount => _buffIds.Count;
        public int DebuffCount => 0;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }

    class FakeAbilityContext : IAbilityContext
    {
        readonly SpecialParameterDataAsset _voltageAsset;
        readonly int _voltage;

        public FakeAbilityContext(ICharacterBuffState self, SpecialParameterDataAsset voltageAsset, int voltage)
        {
            Self = self;
            _voltageAsset = voltageAsset;
            _voltage = voltage;
        }

        public ICharacterBuffState Self { get; }
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
            _voltageAsset != null && parameter == _voltageAsset ? _voltage : 0;

        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
