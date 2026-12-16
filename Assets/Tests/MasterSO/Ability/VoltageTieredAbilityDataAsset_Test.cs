using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class VoltageTieredAbilityDataAsset_Test
{
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(4, 2)]
    [TestCase(5, 3)]
    [TestCase(7, 3)]
    [TestCase(8, 4)]
    [TestCase(9, 4)]
    [TestCase(10, 5)]
    public void CalculateAttackCount_MatchesNagiharaiTiers(int voltage, int expectedAttackCount)
    {
        var created = new List<Object>();
        var voltageAsset = CreateParameter("ボルテージ", 1, 10, created);
        var ability = ScriptableObject.CreateInstance<VoltageTieredAbilityDataAsset>();
        ability.AttackCount = 1;
        ability.Voltage = voltageAsset;
        ability.Tiers = new[]
        {
            new VoltageTieredAbilityDataAsset.Tier { MinVoltage = 1, AttackCount = 1 },
            new VoltageTieredAbilityDataAsset.Tier { MinVoltage = 2, AttackCount = 2 },
            new VoltageTieredAbilityDataAsset.Tier { MinVoltage = 5, AttackCount = 3 },
            new VoltageTieredAbilityDataAsset.Tier { MinVoltage = 8, AttackCount = 4 },
            new VoltageTieredAbilityDataAsset.Tier { MinVoltage = 10, AttackCount = 5 },
        };
        created.Add(ability);

        var context = new FakeAbilityContext(voltage, voltageAsset);

        Assert.AreEqual(expectedAttackCount, ability.CalculateAttackCount(context));

        DestroyAll(created);
    }

    static SpecialParameterDataAsset CreateParameter(string name, int initialValue, int maxValue, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.Name = name;
        asset.InitialValue = initialValue;
        asset.MaxValue = maxValue;
        created.Add(asset);
        return asset;
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }

    class FakeAbilityContext : IAbilityContext
    {
        readonly int _voltage;
        readonly SpecialParameterDataAsset _voltageAsset;

        public FakeAbilityContext(int voltage, SpecialParameterDataAsset voltageAsset)
        {
            _voltage = voltage;
            _voltageAsset = voltageAsset;
        }

        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies => null;
        public IReadOnlyList<ICharacterBuffState> Enemies => null;

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
            parameter == _voltageAsset ? _voltage : 0;

        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
