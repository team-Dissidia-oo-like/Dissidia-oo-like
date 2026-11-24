using NUnit.Framework;
using UnityEngine;

// CharacterStatus.ApplyHeal の検証。最大HPで頭打ち、0以下の量と戦闘不能の対象には何もしない、
// HPストッパー(TryActivate・下限)には触れない。
// 根拠: チケット#317 実装方針「期待される挙動 > CharacterStatus.ApplyHeal」
public class CharacterStatus_ApplyHeal_Test
{
    StubReleaseCondition _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<StubReleaseCondition>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
    }

    // HP50/Max100 に30回復 → 80
    [Test]
    public void ApplyHeal_上限に収まる量はそのまま加算される()
    {
        var character = CreateCharacter(maxHp: 100, hp: 50);

        character.ApplyHeal(30);

        Assert.AreEqual(80, character.CurrentHp.CurrentValue);
    }

    // HP50/Max100 に60回復 → 100(上限クランプ)
    [Test]
    public void ApplyHeal_最大HPを超える量は最大HPで止まる()
    {
        var character = CreateCharacter(maxHp: 100, hp: 50);

        character.ApplyHeal(60);

        Assert.AreEqual(100, character.CurrentHp.CurrentValue);
    }

    // HP50/Max100 にちょうど50回復(境界値)→ 100
    [Test]
    public void ApplyHeal_ちょうど最大HPになる量でも最大HPになる()
    {
        var character = CreateCharacter(maxHp: 100, hp: 50);

        character.ApplyHeal(50);

        Assert.AreEqual(100, character.CurrentHp.CurrentValue);
    }

    // 満タンに回復しても100のまま
    [Test]
    public void ApplyHeal_満タンへの回復は変化しない()
    {
        var character = CreateCharacter(maxHp: 100, hp: 100);

        character.ApplyHeal(10);

        Assert.AreEqual(100, character.CurrentHp.CurrentValue);
    }

    // 量0は何も起きない
    [Test]
    public void ApplyHeal_量0なら変化しない()
    {
        var character = CreateCharacter(maxHp: 100, hp: 50);

        character.ApplyHeal(0);

        Assert.AreEqual(50, character.CurrentHp.CurrentValue);
    }

    // 負の量では減らない
    [Test]
    public void ApplyHeal_負の量ではHPが減らない()
    {
        var character = CreateCharacter(maxHp: 100, hp: 50);

        character.ApplyHeal(-20);

        Assert.AreEqual(50, character.CurrentHp.CurrentValue);
    }

    // 最小の正の量(境界値: 1)は1回復する
    [Test]
    public void ApplyHeal_量1なら1回復する()
    {
        var character = CreateCharacter(maxHp: 100, hp: 50);

        character.ApplyHeal(1);

        Assert.AreEqual(51, character.CurrentHp.CurrentValue);
    }

    // HP0(戦闘不能)は回復しない(蘇生しない)
    [Test]
    public void ApplyHeal_戦闘不能の対象は回復せず蘇生もしない()
    {
        var character = CreateCharacter(maxHp: 100, hp: 0);

        character.ApplyHeal(30);

        Assert.AreEqual(0, character.CurrentHp.CurrentValue);
        Assert.IsFalse(character.IsAlive);
    }

    // HPストッパー発動中(HP=StopHp)の対象も回復できる
    [Test]
    public void ApplyHeal_HpStopper発動中の対象も回復する()
    {
        var character = CreateCharacter(maxHp: 100, hp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動", "解除");
        character.ApplyDamage(1000); // StopHpの30で止まり、ストッパーが発動する

        character.ApplyHeal(20);

        Assert.AreEqual(50, character.CurrentHp.CurrentValue);
    }

    // 回復してもHPストッパーの下限(GetHpFloor)は変わらない
    [Test]
    public void ApplyHeal_HpStopperの下限は変わらない()
    {
        var character = CreateCharacter(maxHp: 100, hp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動", "解除");
        character.ApplyDamage(1000);

        character.ApplyHeal(20);

        Assert.AreEqual(30, character.HpStopper.GetHpFloor());
        Assert.IsFalse(character.HpStopper.IsReleased);
    }

    // 回復では HpStopper.TryActivate を呼ばない(未発動のストッパーを持つ対象のHPがStopHp以下のまま回復しても、発動扱いにならない)
    [Test]
    public void ApplyHeal_HpStopperのTryActivateを呼ばない()
    {
        var character = CreateCharacter(maxHp: 100, hp: 10);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動", "解除"); // HP10 <= StopHp30 だが、ダメージ経由では発動していない

        character.ApplyHeal(5); // 15、まだStopHp以下

        Assert.AreEqual(15, character.CurrentHp.CurrentValue);
        Assert.IsFalse(character.HpStopper.HasActivated);
        Assert.IsFalse(character.HpStopper.HasPendingActivationNotice);
    }

    static CharacterStatus CreateCharacter(int maxHp, int hp)
    {
        var character = new CharacterStatus("id", "name", null, CharacterTeam.Player, speed: 10f, attack: 10f, defense: 0f, maxHp: maxHp);
        character.SetCurrentHp(hp);
        return character;
    }

    class StubReleaseCondition : HpStopperReleaseCondition
    {
        public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) => false;
    }
}
