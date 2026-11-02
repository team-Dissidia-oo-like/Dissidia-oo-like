using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// アドレナリン(AdrenalineBuffDataAsset)単体の性質の検証。
// 根拠: チケット#364 実装方針「2. アドレナリン」
// - フィールド: float DamageRatePerHit = 0.05f
// - ヒットの順番(hitIndex。0始まり)ごとの倍率は 1 + DamageRatePerHit × hitIndex(1発目1、2発目1.05、3発目1.10…)
public class AdrenalineBuffDataAsset_Test
{
    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    AdrenalineBuffDataAsset CreateAdrenaline()
    {
        var asset = ScriptableObject.CreateInstance<AdrenalineBuffDataAsset>();
        asset.Name = "アドレナリン";
        asset.DurationTurns = 3;
        _created.Add(asset);
        return asset;
    }

    // アドレナリンはバフ(BuffDataAssetの派生)である
    [Test]
    public void アドレナリンはBuffDataAssetの派生()
    {
        Assert.IsInstanceOf<BuffDataAsset>(CreateAdrenaline());
    }

    // 1ヒットあたりの上がり幅の既定値は0.05(5%)
    [Test]
    public void DamageRatePerHitの既定値は0点05()
    {
        Assert.AreEqual(0.05f, CreateAdrenaline().DamageRatePerHit, 0.00001f);
    }

    // ヒットの倍率は 1 + 0.05 × hitIndex(1発目=1、2発目=1.05、3発目=1.10、8発目=1.35)
    [TestCase(0, 1f)]
    [TestCase(1, 1.05f)]
    [TestCase(2, 1.10f)]
    [TestCase(7, 1.35f)]
    public void GetHitDamageMultiplier_ヒットの順番に応じて1足す0点05かけるhitIndex(int hitIndex, float expected)
    {
        Assert.AreEqual(expected, CreateAdrenaline().GetHitDamageMultiplier(hitIndex), 0.00001f);
    }

    // DamageRatePerHitを変えると、その割合で倍率が決まる(0.1 × 3発目(hitIndex2) → 1.2)
    [Test]
    public void GetHitDamageMultiplier_DamageRatePerHitの値を使う()
    {
        var adrenaline = CreateAdrenaline();
        adrenaline.DamageRatePerHit = 0.1f;

        Assert.AreEqual(1.2f, adrenaline.GetHitDamageMultiplier(2), 0.00001f);
    }
}
