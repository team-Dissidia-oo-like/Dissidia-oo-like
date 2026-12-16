using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 加速(AccelerationBuffDataAsset)単体の性質の検証。
// 根拠: チケット#364 実装方針「1. 加速」
// - フィールド: SpecialParameterDataAsset Voltage、float AttackRatePerVoltage = 0.03f
// - 攻撃力の倍率は 1 + AttackRatePerVoltage × ボルテージ。ボルテージは渡された関数で引く持ち主の値。Voltageがnullなら倍率は1
// - HastensOnOwnTurnEnd は true(持ち主の手番の終わりに次の行動順を1つ上げる)
public class AccelerationBuffDataAsset_Test
{
    List<Object> _created;
    SpecialParameterDataAsset _voltage;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        _voltage.Name = "ボルテージ";
        _voltage.InitialValue = 0;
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

    AccelerationBuffDataAsset CreateAcceleration(SpecialParameterDataAsset voltage)
    {
        var asset = ScriptableObject.CreateInstance<AccelerationBuffDataAsset>();
        asset.Name = "加速";
        asset.DurationTurns = 3;
        asset.Voltage = voltage;
        _created.Add(asset);
        return asset;
    }

    // 加速はバフ(BuffDataAssetの派生)である
    [Test]
    public void 加速はBuffDataAssetの派生()
    {
        Assert.IsInstanceOf<BuffDataAsset>(CreateAcceleration(_voltage));
    }

    // ボルテージ1あたりの攻撃力の上がり幅の既定値は0.03(3%)
    [Test]
    public void AttackRatePerVoltageの既定値は0点03()
    {
        Assert.AreEqual(0.03f, CreateAcceleration(_voltage).AttackRatePerVoltage, 0.00001f);
    }

    // 攻撃力の倍率は 1 + 0.03 × ボルテージ(ボルテージ0→1、1→1.03、5→1.15、10→1.3)
    [TestCase(0, 1f)]
    [TestCase(1, 1.03f)]
    [TestCase(5, 1.15f)]
    [TestCase(10, 1.3f)]
    public void GetAttackMultiplier_ボルテージに応じて1足す0点03かけるボルテージ(int voltageValue, float expected)
    {
        var acceleration = CreateAcceleration(_voltage);

        var multiplier = acceleration.GetAttackMultiplier(parameter => voltageValue);

        Assert.AreEqual(expected, multiplier, 0.00001f);
    }

    // 倍率は、関数にVoltageに設定したアセットを渡して引いた値で決まる(別の特殊パラメータの値は使わない)
    [Test]
    public void GetAttackMultiplier_Voltageに設定したアセットの値を引く()
    {
        var acceleration = CreateAcceleration(_voltage);

        var multiplier = acceleration.GetAttackMultiplier(parameter => parameter == _voltage ? 10 : 0);

        Assert.AreEqual(1.3f, multiplier, 0.00001f);
    }

    // AttackRatePerVoltageを変えると、その割合で倍率が決まる(0.1 × ボルテージ4 → 1.4)
    [Test]
    public void GetAttackMultiplier_AttackRatePerVoltageの値を使う()
    {
        var acceleration = CreateAcceleration(_voltage);
        acceleration.AttackRatePerVoltage = 0.1f;

        var multiplier = acceleration.GetAttackMultiplier(parameter => 4);

        Assert.AreEqual(1.4f, multiplier, 0.00001f);
    }

    // Voltageが未設定(null)なら、引いた値に関係なく倍率は1
    [Test]
    public void GetAttackMultiplier_Voltageがnullなら1()
    {
        var acceleration = CreateAcceleration(null);

        var multiplier = acceleration.GetAttackMultiplier(parameter => 10);

        Assert.AreEqual(1f, multiplier);
    }

    // 加速は持ち主の手番の終わりに次の行動順を上げる効果である
    [Test]
    public void HastensOnOwnTurnEndはtrue()
    {
        Assert.IsTrue(CreateAcceleration(_voltage).HastensOnOwnTurnEnd);
    }
}
