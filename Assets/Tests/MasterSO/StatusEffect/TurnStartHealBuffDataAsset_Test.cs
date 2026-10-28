using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 風の恵み(TurnStartHealBuffDataAsset)の素早さ加減算と、回復量の計算を検証する。
// 根拠: チケット#319 実装方針「期待される挙動 > TurnStartHealBuffDataAsset」
// 前提(実装方針のシグネチャ): フィールド HealAttackMultiplier(既定0.5)・SpeedUpAmount(既定10)、
// OnApplied/OnRemoved(CharacterStatus, StatusEffectManager)、int CalculateHealAmount(CharacterStatus source)
public class TurnStartHealBuffDataAsset_Test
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

    // 付与されると、対象の素早さがSpeedUpAmount分だけ上がる(10→20)
    [Test]
    public void OnApplied_素早さがSpeedUpAmount分だけ増える()
    {
        var buff = CreateBuff();
        var target = CreateCharacter(speed: 10f, attack: 0f);

        buff.OnApplied(target, null);

        Assert.AreEqual(20f, target.Speed);
    }

    // SpeedUpAmountを変えれば、その分だけ上がる(固定の10ではなく調整可能な値)
    [Test]
    public void OnApplied_SpeedUpAmountを変えるとその分だけ増える()
    {
        var buff = CreateBuff();
        buff.SpeedUpAmount = 3f;
        var target = CreateCharacter(speed: 10f, attack: 0f);

        buff.OnApplied(target, null);

        Assert.AreEqual(13f, target.Speed);
    }

    // 解除されると、上げた分の素早さが元に戻る(OnApplied→OnRemovedで元の値)
    [Test]
    public void OnRemoved_OnAppliedの後に呼ぶと素早さが元に戻る()
    {
        var buff = CreateBuff();
        var target = CreateCharacter(speed: 10f, attack: 0f);
        buff.OnApplied(target, null);

        buff.OnRemoved(target, null);

        Assert.AreEqual(10f, target.Speed);
    }

    // 対象がnullでも例外にならない(OnApplied)
    [Test]
    public void OnApplied_対象がnullでも例外にならない()
    {
        var buff = CreateBuff();

        Assert.DoesNotThrow(() => buff.OnApplied(null, null));
    }

    // 対象がnullでも例外にならない(OnRemoved)
    [Test]
    public void OnRemoved_対象がnullでも例外にならない()
    {
        var buff = CreateBuff();

        Assert.DoesNotThrow(() => buff.OnRemoved(null, null));
    }

    // 回復量は付与者のAttack×0.5を丸めた値。Attack=20 → 10(割り切れる)
    // Attack=15 → 7.5 → 偶数丸めで8、Attack=25 → 12.5 → 偶数丸めで12、Attack=5 → 2.5 → 偶数丸めで2、
    // Attack=1 → 0.5 → 偶数丸めで0、Attack=0 → 0
    [TestCase(20f, 10)]
    [TestCase(15f, 8)]
    [TestCase(25f, 12)]
    [TestCase(5f, 2)]
    [TestCase(1f, 0)]
    [TestCase(0f, 0)]
    public void CalculateHealAmount_AttackのHealAttackMultiplier倍を偶数丸めで返す(float attack, int expected)
    {
        var buff = CreateBuff();
        var source = CreateCharacter(speed: 10f, attack: attack);

        Assert.AreEqual(expected, buff.CalculateHealAmount(source));
    }

    // 付与者のAttackが負の値でも、回復量は0(負にならない)
    [Test]
    public void CalculateHealAmount_Attackが負なら0()
    {
        var buff = CreateBuff();
        var source = CreateCharacter(speed: 10f, attack: -10f);

        Assert.AreEqual(0, buff.CalculateHealAmount(source));
    }

    // 付与者がnullなら回復量は0(例外にならない)
    [Test]
    public void CalculateHealAmount_付与者がnullなら0()
    {
        var buff = CreateBuff();

        Assert.AreEqual(0, buff.CalculateHealAmount(null));
    }

    // 倍率を変えれば回復量も変わる(Attack=20・倍率1.5 → 30)
    [Test]
    public void CalculateHealAmount_HealAttackMultiplierを変えると回復量も変わる()
    {
        var buff = CreateBuff();
        buff.HealAttackMultiplier = 1.5f;
        var source = CreateCharacter(speed: 10f, attack: 20f);

        Assert.AreEqual(30, buff.CalculateHealAmount(source));
    }

    // 倍率が負でも、回復量は0(負にならない)
    [Test]
    public void CalculateHealAmount_倍率が負でも0()
    {
        var buff = CreateBuff();
        buff.HealAttackMultiplier = -0.5f;
        var source = CreateCharacter(speed: 10f, attack: 20f);

        Assert.AreEqual(0, buff.CalculateHealAmount(source));
    }

    // 既定値は、回復が付与者のAttack×0.5・素早さ+10(アセットを新規作成した状態)
    [Test]
    public void 既定値は倍率0_5と素早さ10()
    {
        var buff = CreateBuff();

        Assert.AreEqual(0.5f, buff.HealAttackMultiplier);
        Assert.AreEqual(10f, buff.SpeedUpAmount);
    }

    TurnStartHealBuffDataAsset CreateBuff()
    {
        var asset = ScriptableObject.CreateInstance<TurnStartHealBuffDataAsset>();
        asset.Name = "風の恵み";
        asset.DurationTurns = 4;
        _created.Add(asset);
        return asset;
    }

    static CharacterStatus CreateCharacter(float speed, float attack) =>
        new CharacterStatus("target", "Target", null, CharacterTeam.Player, speed, attack, 0f, 100);
}
