using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class VoltageScaledSelfDamageAbilityDataAsset_Test
{
    [TestCase(5, 200, 1.5f, 150f)]
    [TestCase(1, 100, 1.5f, 15f)]
    [TestCase(5, 200, 2f, 200f)]
    public void CalculatePower_ScalesWithVoltageAndSelfHp(int voltage, int selfHp, float multiplier, float expectedPower)
    {
        var created = new List<Object>();
        var voltageAsset = CreateParameter("ボルテージ", 1, 10, created);
        var ability = ScriptableObject.CreateInstance<VoltageScaledSelfDamageAbilityDataAsset>();
        ability.Voltage = voltageAsset;
        ability.Multiplier = multiplier;
        created.Add(ability);

        var context = new FakeAbilityContext(voltage, voltageAsset, selfHp);

        Assert.AreEqual(expectedPower, ability.CalculatePower(context), 0.001f);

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
        readonly int _selfHp;

        public FakeAbilityContext(int voltage, SpecialParameterDataAsset voltageAsset, int selfHp)
        {
            _voltage = voltage;
            _voltageAsset = voltageAsset;
            _selfHp = selfHp;
        }

        public ICharacterBuffState Self => null;
        public IReadOnlyList<ICharacterBuffState> Allies => null;
        public IReadOnlyList<ICharacterBuffState> Enemies => null;

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) =>
            parameter == _voltageAsset ? _voltage : 0;

        public int GetSelfCurrentHp() => _selfHp;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
