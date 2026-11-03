using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// StatusEffectManager.GetAttackMultiplier(加速)と GetHitDamageMultiplier(アドレナリン)が、
// 持ち主に付いている効果の倍率を掛け合わせて返すことの検証。基底(StatusEffectDataAsset)の既定値も扱う。
// 根拠: チケット#364 実装方針「1. 加速」「2. アドレナリン」
// - StatusEffectDataAsset: GetAttackMultiplier(Func<SpecialParameterDataAsset, int>) => 1、GetHitDamageMultiplier(int) => 1、HastensOnOwnTurnEnd => false
// - StatusEffectManager.GetAttackMultiplier(characterId, getSpecialParameterValue): そのキャラに付いている効果の倍率を掛け合わせる(効果が無ければ1)
// - StatusEffectManager.GetHitDamageMultiplier(characterId, hitIndex): 付いている効果の倍率を掛け合わせる
// 「掛け合わせる」の確認には、名前違いの加速・アドレナリンを2つずつ使う(同名だと上書きされて1つになるため)
public class StatusEffectManager_AttackAndHitMultiplier_Test
{
    ReductionBattleFixture _f;
    List<Object> _created;
    SpecialParameterDataAsset _voltage;
    CharacterStatus _holder;
    CharacterStatus _other;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _created = new List<Object>();
        _voltage = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        _voltage.Name = "ボルテージ";
        _voltage.InitialValue = 0;
        _voltage.MaxValue = 10;
        _created.Add(_voltage);
        _holder = _f.Players[0];
        _other = _f.Players[1];
        _f.AssertParticipants(_holder, _other);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
        _f.Dispose();
    }

    AccelerationBuffDataAsset CreateAcceleration(string name = "加速")
    {
        var asset = ScriptableObject.CreateInstance<AccelerationBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.Voltage = _voltage;
        _created.Add(asset);
        return asset;
    }

    AdrenalineBuffDataAsset CreateAdrenaline(string name = "アドレナリン")
    {
        var asset = ScriptableObject.CreateInstance<AdrenalineBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        _created.Add(asset);
        return asset;
    }

    // ボルテージは常に10を返す(加速1つで1.3倍)
    static int VoltageTen(SpecialParameterDataAsset parameter) => 10;

    // ---- 基底の既定値 ----

    // 加速・アドレナリン以外の効果(素のバフ)は、攻撃力の倍率もヒットの倍率も1で、手番の終わりに行動順を上げない
    [Test]
    public void 基底の効果は攻撃力の倍率1でヒットの倍率1で行動順を上げない()
    {
        var buff = _f.CreateBuff("素のバフ");

        Assert.AreEqual(1f, buff.GetAttackMultiplier(VoltageTen));
        Assert.AreEqual(1f, buff.GetHitDamageMultiplier(3));
        Assert.IsFalse(buff.HastensOnOwnTurnEnd);
    }

    // ---- GetAttackMultiplier(加速) ----

    // 効果が何も付いていなければ1
    [Test]
    public void GetAttackMultiplier_効果が無ければ1()
    {
        Assert.AreEqual(1f, _f.Manager.GetAttackMultiplier(_holder.Id, VoltageTen));
    }

    // 攻撃力を変えない効果(素のバフ・アドレナリン)だけなら1のまま
    [Test]
    public void GetAttackMultiplier_攻撃力を変えない効果だけなら1()
    {
        _f.Manager.TryApply(_holder.Id, _f.CreateBuff("素のバフ"), _holder);
        _f.Manager.TryApply(_holder.Id, CreateAdrenaline(), _holder);

        Assert.AreEqual(1f, _f.Manager.GetAttackMultiplier(_holder.Id, VoltageTen));
    }

    // 加速が付いていれば、渡した関数で引いたボルテージ(10)に応じて1.3
    [Test]
    public void GetAttackMultiplier_加速が付いていればボルテージ10で1点3()
    {
        _f.Manager.TryApply(_holder.Id, CreateAcceleration(), _holder);

        Assert.AreEqual(1.3f, _f.Manager.GetAttackMultiplier(_holder.Id, VoltageTen), 0.00001f);
    }

    // 加速が2つ付いていれば、倍率は掛け合わされる(1.3 × 1.3 = 1.69)
    [Test]
    public void GetAttackMultiplier_2つの加速の倍率は掛け合わされる()
    {
        _f.Manager.TryApply(_holder.Id, CreateAcceleration("加速A"), _holder);
        _f.Manager.TryApply(_holder.Id, CreateAcceleration("加速B"), _holder);

        Assert.AreEqual(1.3f * 1.3f, _f.Manager.GetAttackMultiplier(_holder.Id, VoltageTen), 0.00001f);
    }

    // 倍率は持ち主のものだけ。別のキャラに付いた加速は関係しない
    [Test]
    public void GetAttackMultiplier_別のキャラの加速は関係しない()
    {
        _f.Manager.TryApply(_other.Id, CreateAcceleration(), _other);

        Assert.AreEqual(1f, _f.Manager.GetAttackMultiplier(_holder.Id, VoltageTen));
    }

    // 加速が解除されると1に戻る
    [Test]
    public void GetAttackMultiplier_解除されると1に戻る()
    {
        var acceleration = CreateAcceleration();
        _f.Manager.TryApply(_holder.Id, acceleration, _holder);

        _f.Manager.TryRemoveEffect(_holder.Id, acceleration);

        Assert.AreEqual(1f, _f.Manager.GetAttackMultiplier(_holder.Id, VoltageTen));
    }

    // ---- GetHitDamageMultiplier(アドレナリン) ----

    // 効果が何も付いていなければ、何発目でも1
    [TestCase(0)]
    [TestCase(2)]
    public void GetHitDamageMultiplier_効果が無ければ1(int hitIndex)
    {
        Assert.AreEqual(1f, _f.Manager.GetHitDamageMultiplier(_holder.Id, hitIndex));
    }

    // ヒットの倍率を変えない効果(素のバフ・加速)だけなら1のまま
    [Test]
    public void GetHitDamageMultiplier_ヒットの倍率を変えない効果だけなら1()
    {
        _f.Manager.TryApply(_holder.Id, _f.CreateBuff("素のバフ"), _holder);
        _f.Manager.TryApply(_holder.Id, CreateAcceleration(), _holder);

        Assert.AreEqual(1f, _f.Manager.GetHitDamageMultiplier(_holder.Id, 2));
    }

    // アドレナリンが付いていれば、1発目1・2発目1.05・3発目1.10
    [TestCase(0, 1f)]
    [TestCase(1, 1.05f)]
    [TestCase(2, 1.10f)]
    public void GetHitDamageMultiplier_アドレナリンが付いていればヒットの順番に応じた倍率(int hitIndex, float expected)
    {
        _f.Manager.TryApply(_holder.Id, CreateAdrenaline(), _holder);

        Assert.AreEqual(expected, _f.Manager.GetHitDamageMultiplier(_holder.Id, hitIndex), 0.00001f);
    }

    // アドレナリンが2つ付いていれば、倍率は掛け合わされる(3発目: 1.1 × 1.1 = 1.21)
    [Test]
    public void GetHitDamageMultiplier_2つのアドレナリンの倍率は掛け合わされる()
    {
        _f.Manager.TryApply(_holder.Id, CreateAdrenaline("アドレナリンA"), _holder);
        _f.Manager.TryApply(_holder.Id, CreateAdrenaline("アドレナリンB"), _holder);

        Assert.AreEqual(1.1f * 1.1f, _f.Manager.GetHitDamageMultiplier(_holder.Id, 2), 0.00001f);
    }

    // 倍率は持ち主のものだけ。別のキャラに付いたアドレナリンは関係しない
    [Test]
    public void GetHitDamageMultiplier_別のキャラのアドレナリンは関係しない()
    {
        _f.Manager.TryApply(_other.Id, CreateAdrenaline(), _other);

        Assert.AreEqual(1f, _f.Manager.GetHitDamageMultiplier(_holder.Id, 2));
    }
}
