using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// VoltageTieredAbilityDataAsset.ResolveEnhancedName(ボルテージの段階で変化しているときの表示名)を検証する(ticket-265)。
// 段階の選び方はCalculateAttackCountと同じ: Tiersを先頭から調べ、ボルテージ >= MinVoltage を満たす最後の段階を使う。
public class VoltageTieredAbilityDataAsset_EnhancedName_Test
{
    List<Object> _created;
    SpecialParameterDataAsset _voltage;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        _voltage.Name = "ボルテージ";
        _voltage.InitialValue = 1;
        _voltage.MaxValue = 10;
        _created.Add(_voltage);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // 各段階の境界(MinVoltageちょうど・その手前)で、満たす最後の段階のEnhancedNameを返し、その段階が空ならnullを返す
    [TestCase(1, null)]
    [TestCase(2, "技+")]
    [TestCase(4, "技+")]
    [TestCase(5, "技++")]
    [TestCase(7, "技++")]
    [TestCase(8, "技+++")]
    [TestCase(9, "技+++")]
    [TestCase(10, "技++++")]
    public void ResolveEnhancedName_満たす最後の段階のEnhancedNameを返す(int voltage, string expected)
    {
        var ability = CreateAbility(
            Tier(1, 1, ""),
            Tier(2, 2, "技+"),
            Tier(5, 3, "技++"),
            Tier(8, 4, "技+++"),
            Tier(10, 5, "技++++"));

        Assert.AreEqual(expected, ability.ResolveEnhancedName(ContextWithVoltage(voltage)));
    }

    // 選ばれた段階のEnhancedNameが空文字なら、null(変化なし扱い)を返す(空文字のまま返さない)
    [Test]
    public void ResolveEnhancedName_選ばれた段階のEnhancedNameが空文字ならnullを返す()
    {
        var ability = CreateAbility(Tier(1, 1, ""));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithVoltage(1)));
    }

    // 選ばれた段階のEnhancedNameがnullなら、nullを返す
    [Test]
    public void ResolveEnhancedName_選ばれた段階のEnhancedNameがnullならnullを返す()
    {
        var ability = CreateAbility(Tier(1, 1, null));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithVoltage(1)));
    }

    // 選ばれた段階のEnhancedNameが空のとき、手前の段階のEnhancedNameへフォールバックせずnullを返す
    [Test]
    public void ResolveEnhancedName_選ばれた段階が空なら手前の段階へフォールバックせずnullを返す()
    {
        var ability = CreateAbility(
            Tier(1, 2, "技+"),
            Tier(5, 3, ""));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithVoltage(5)));
    }

    // ボルテージがどの段階のMinVoltageにも届かなければ、nullを返す
    [Test]
    public void ResolveEnhancedName_どの段階も満たさないとnullを返す()
    {
        var ability = CreateAbility(
            Tier(2, 2, "技+"),
            Tier(5, 3, "技++"));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithVoltage(1)));
    }

    // Tiersが空なら、nullを返す
    [Test]
    public void ResolveEnhancedName_Tiersが空ならnullを返す()
    {
        var ability = CreateAbility();

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithVoltage(10)));
    }

    // Tiersがnullなら、例外を投げずにnullを返す
    [Test]
    public void ResolveEnhancedName_Tiersがnullならnullを返す()
    {
        var ability = CreateAbility();
        ability.Tiers = null;

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithVoltage(10)));
    }

    // Tiersが昇順に並んでいなくても、先頭から調べて「満たす最後の段階」(配列上で最後)のEnhancedNameを返す
    [Test]
    public void ResolveEnhancedName_昇順でないTiersでも満たす最後の段階のEnhancedNameを返す()
    {
        var ability = CreateAbility(
            Tier(1, 1, "A"),
            Tier(5, 3, "B"),
            Tier(2, 2, "C"));

        Assert.AreEqual("C", ability.ResolveEnhancedName(ContextWithVoltage(6)));
    }

    // 判定に使うボルテージは、アビリティに設定されたVoltageの値である(別の特殊パラメータの値では判定しない)
    [Test]
    public void ResolveEnhancedName_設定されたVoltageの値で判定する()
    {
        var other = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        other.Name = "別のパラメータ";
        _created.Add(other);
        var ability = CreateAbility(
            Tier(1, 1, ""),
            Tier(5, 3, "技++"));
        var context = new FakeAbilityContext(new Dictionary<SpecialParameterDataAsset, int>
        {
            { _voltage, 1 },
            { other, 10 },
        });

        Assert.IsNull(ability.ResolveEnhancedName(context));
    }

    // 表示名と同じ段階の攻撃回数が使われる(EnhancedNameの追加で既存の攻撃回数の段階選択が壊れない)
    [Test]
    public void CalculateAttackCount_EnhancedNameを設定しても満たす最後の段階の攻撃回数を返す()
    {
        var ability = CreateAbility(
            Tier(1, 1, ""),
            Tier(5, 3, "技++"));

        Assert.AreEqual(3, ability.CalculateAttackCount(ContextWithVoltage(5)));
    }

    VoltageTieredAbilityDataAsset CreateAbility(params VoltageTieredAbilityDataAsset.Tier[] tiers)
    {
        var ability = ScriptableObject.CreateInstance<VoltageTieredAbilityDataAsset>();
        ability.Name = "技";
        ability.AttackCount = 1;
        ability.Voltage = _voltage;
        ability.Tiers = tiers;
        _created.Add(ability);
        return ability;
    }

    static VoltageTieredAbilityDataAsset.Tier Tier(int minVoltage, int attackCount, string enhancedName) =>
        new VoltageTieredAbilityDataAsset.Tier
        {
            MinVoltage = minVoltage,
            AttackCount = attackCount,
            EnhancedName = enhancedName,
        };

    FakeAbilityContext ContextWithVoltage(int voltage) =>
        new FakeAbilityContext(new Dictionary<SpecialParameterDataAsset, int> { { _voltage, voltage } });

    class FakeAbilityContext : IAbilityContext
    {
        readonly Dictionary<SpecialParameterDataAsset, int> _values;

        public FakeAbilityContext(Dictionary<SpecialParameterDataAsset, int> values)
        {
            _values = values;
        }

        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies => null;
        public IReadOnlyList<ICharacterBuffState> Enemies => null;

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
            parameter != null && _values.TryGetValue(parameter, out var value) ? value : 0;

        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
