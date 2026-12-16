using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// EX-グラビティの威力(VoltageScaledSelfDamageAbilityDataAsset.CalculatePower)の検証。
// 威力 = 使用者の最大HP × ボルテージ × 10 × Multiplier ÷ 100(チケット#424で現在HPから最大HPに変更)
public class VoltageScaledSelfDamageAbilityDataAsset_Test
{
    readonly List<Object> _created = new();
    SpecialParameterDataAsset _voltage;

    [SetUp]
    public void SetUp()
    {
        _voltage = CreateParameter("ボルテージ", 1, 10);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // 威力は最大HP・ボルテージ・倍率に比例する(現在HPは最大HPと同じ満タンの状態)
    [TestCase(5, 200, 1.5f, 150f)]
    [TestCase(1, 100, 1.5f, 15f)]
    [TestCase(5, 200, 2f, 200f)]
    [TestCase(10, 200, 1.5f, 300f)]
    public void CalculatePower_最大HPとボルテージと倍率に比例する(int voltage, int maxHp, float multiplier, float expectedPower)
    {
        var ability = CreateAbility(multiplier);

        var context = new FakeAbilityContext(voltage, _voltage, currentHp: maxHp, maxHp: maxHp);

        Assert.AreEqual(expectedPower, ability.CalculatePower(context), 0.001f);
    }

    // 現在HPが減っていても、威力は最大HPで決まり変わらない(最大HP200・現在HP50・ボルテージ5・倍率1.5で150)
    [TestCase(200, TestName = "CalculatePower_現在HPが満タンなら150")]
    [TestCase(50, TestName = "CalculatePower_現在HPが減っていても150")]
    [TestCase(1, TestName = "CalculatePower_境界_現在HPが1でも150")]
    public void CalculatePower_現在HPによらず最大HPで決まる(int currentHp)
    {
        var ability = CreateAbility(1.5f);

        var context = new FakeAbilityContext(5, _voltage, currentHp: currentHp, maxHp: 200);

        Assert.AreEqual(150f, ability.CalculatePower(context), 0.001f);
    }

    // 本物の文脈(AbilityContext)でも、使用者のCharacterStatus.MaxHpから威力を求める。
    // 最大HP1000・現在HP250・ボルテージ5・倍率1.5なら 1000 × 5 × 10 × 1.5 ÷ 100 = 750
    [Test]
    public void CalculatePower_本物の文脈では使用者の最大HPを使う()
    {
        var ability = CreateAbility(1.5f);
        var f = FormulaBattleFixture.Create(new[] { 80f }, new[] { 80f });
        try
        {
            var user = f.Players[0];
            Assert.AreEqual(FormulaBattleFixture.Hp, user.MaxHp, "前提: 最大HP");
            user.SetCurrentHp(250);
            f.SpecialParameterManager.Register(user.Id, _voltage);
            f.SpecialParameterManager.Increment(user.Id, _voltage, 4); // 初期値1 → 5

            Assert.AreEqual(750f, ability.CalculatePower(f.CreateContext(user)), 0.001f);
        }
        finally
        {
            f.Dispose();
        }
    }

    // 最大HPを扱わない文脈(GetSelfMaxHpの既定実装)では、威力は0
    [Test]
    public void CalculatePower_最大HPを返さない文脈では0()
    {
        var ability = CreateAbility(1.5f);

        var context = new DefaultMaxHpContext(5, _voltage);

        Assert.AreEqual(0f, ability.CalculatePower(context), 0.001f);
    }

    VoltageScaledSelfDamageAbilityDataAsset CreateAbility(float multiplier)
    {
        var ability = ScriptableObject.CreateInstance<VoltageScaledSelfDamageAbilityDataAsset>();
        ability.Voltage = _voltage;
        ability.Multiplier = multiplier;
        _created.Add(ability);
        return ability;
    }

    SpecialParameterDataAsset CreateParameter(string name, int initialValue, int maxValue)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.Name = name;
        asset.InitialValue = initialValue;
        asset.MaxValue = maxValue;
        _created.Add(asset);
        return asset;
    }

    // 現在HPと最大HPを別々に返す文脈
    class FakeAbilityContext : IAbilityContext
    {
        readonly int _voltage;
        readonly SpecialParameterDataAsset _voltageAsset;
        readonly int _currentHp;
        readonly int _maxHp;

        public FakeAbilityContext(int voltage, SpecialParameterDataAsset voltageAsset, int currentHp, int maxHp)
        {
            _voltage = voltage;
            _voltageAsset = voltageAsset;
            _currentHp = currentHp;
            _maxHp = maxHp;
        }

        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies => null;
        public IReadOnlyList<ICharacterBuffState> Enemies => null;

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
            parameter == _voltageAsset ? _voltage : 0;

        public int GetSelfCurrentHp() => _currentHp;
        public int GetSelfMaxHp() => _maxHp;
        // 無制限(回数制限なし)として扱う
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }

    // GetSelfMaxHpを実装しない(既定実装を使う)文脈。現在HPは200を返す
    class DefaultMaxHpContext : IAbilityContext
    {
        readonly int _voltage;
        readonly SpecialParameterDataAsset _voltageAsset;

        public DefaultMaxHpContext(int voltage, SpecialParameterDataAsset voltageAsset)
        {
            _voltage = voltage;
            _voltageAsset = voltageAsset;
        }

        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies => null;
        public IReadOnlyList<ICharacterBuffState> Enemies => null;

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
            parameter == _voltageAsset ? _voltage : 0;

        public int GetSelfCurrentHp() => 200;
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
