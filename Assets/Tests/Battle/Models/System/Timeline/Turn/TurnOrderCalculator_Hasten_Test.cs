using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// TurnOrderCalculator.Hasten(加速による行動順の繰り上げ)の検証。
// 根拠: チケット#364 実装方針「1. 加速 > 行動順」
// - Hasten(CharacterStatus target, IReadOnlyList<CharacterStatus> characters): 既存のDelayの逆。今の行動順予測(Simulate)で
//   targetの次の出番の直前にいる別キャラの、その出番より前にtargetが来るよう、targetのゲージ(NextTurnCount)を書き換える
// - targetが既に先頭(次に行動する)なら何もしない
// - 書き換えたときだけイベント Hastened を発火する
// NOTE: maxHpは1以上にする(0だと戦闘不能扱いで行動順から外れる。TurnOrderCalculator_Testと同じ)
public class TurnOrderCalculator_Hasten_Test
{
    // 2人で、2番目のtargetを上げると先頭の別キャラと入れ替わる(15:10の速度比で最初の2枠は1回ずつ)
    [Test]
    public void Hasten_2番目のtargetが先頭の別キャラより前に来る()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var before = calculator.Simulate(characters, 2);
        Assert.AreEqual(new[] { fast, slow }, before.Select(n => n.Actor).ToArray(), "前提: 上げる前は fast → slow");

        calculator.Hasten(slow, characters);

        var after = calculator.Simulate(characters, 2);
        Assert.AreEqual(new[] { slow, fast }, after.Select(n => n.Actor).ToArray());
    }

    // 3人で、3番目のtargetを上げると直前の別キャラの前に1つだけ上がる(先頭までは上がらない)。
    // a(速度20: 5tick)、b(速度15: 6.67tick)、t(速度12: 8.33tick)。a→b→t が a→t→b になる
    [Test]
    public void Hasten_3番目のtargetは1つだけ上がる()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 20f, 0f, 0f, 1);
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 15f, 0f, 0f, 1);
        var t = new CharacterStatus("t", "T", null, CharacterTeam.Player, 12f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { a, b, t };
        var calculator = new TurnOrderCalculator();
        var before = calculator.Simulate(characters, 3);
        Assert.AreEqual(new[] { a, b, t }, before.Select(n => n.Actor).ToArray(), "前提: 上げる前は a → b → t");

        calculator.Hasten(t, characters);

        var after = calculator.Simulate(characters, 3);
        Assert.AreEqual(new[] { a, t, b }, after.Select(n => n.Actor).ToArray());
    }

    // 直前の別キャラがtargetより前に2回出番を持つ場合、その「直前の出番(2回目)」より前に上がる(1回目より前までは上がらない)。
    // 敵(速度30: 3.33/6.67/10tick)、味方(速度12: 8.33tick)。敵→敵→味方 が 敵→味方→敵 になる
    [Test]
    public void Hasten_直前の別キャラが複数回先に動くときは直前の出番の前に上がる()
    {
        var enemy = new CharacterStatus("enemy", "Enemy", null, CharacterTeam.Enemy, 30f, 0f, 0f, 1);
        var ally = new CharacterStatus("ally", "Ally", null, CharacterTeam.Player, 12f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { enemy, ally };
        var calculator = new TurnOrderCalculator();
        var before = calculator.Simulate(characters, 3);
        Assert.AreEqual(new[] { enemy, enemy, ally }, before.Select(n => n.Actor).ToArray(), "前提: 上げる前は 敵 → 敵 → 味方");

        calculator.Hasten(ally, characters);

        var after = calculator.Simulate(characters, 3);
        Assert.AreEqual(new[] { enemy, ally, enemy }, after.Select(n => n.Actor).ToArray());
    }

    // 書き換えるのはtargetのゲージだけで、他のキャラのゲージは変わらない
    [Test]
    public void Hasten_他のキャラのゲージは変わらない()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1) { NextTurnCount = 10f };
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();

        calculator.Hasten(slow, characters);

        Assert.AreEqual(10f, fast.NextTurnCount);
    }

    // 上げたときはtargetのゲージが増える(次の出番までが短くなる)
    [Test]
    public void Hasten_上げたときはtargetのゲージが増える()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1) { NextTurnCount = 5f };
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();

        calculator.Hasten(slow, characters);

        Assert.Greater(slow.NextTurnCount, 5f);
    }

    // 戦闘不能のキャラは予測に出ないので、直前にいる別キャラとして数えない。
    // fast(15)・戦闘不能(14)・slow(10)で slow を上げると、生きている fast の前に来る
    [Test]
    public void Hasten_戦闘不能のキャラは飛ばして生きている直前のキャラの前に来る()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var deadMid = new CharacterStatus("deadMid", "DeadMid", null, CharacterTeam.Enemy, 14f, 0f, 0f, 1);
        deadMid.SetCurrentHp(0);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, deadMid, slow };
        var calculator = new TurnOrderCalculator();

        calculator.Hasten(slow, characters);

        var after = calculator.Simulate(characters, 2);
        Assert.AreEqual(new[] { slow, fast }, after.Select(n => n.Actor).ToArray());
    }

    // targetが既に先頭(次に行動する)なら、ゲージを書き換えない
    [Test]
    public void Hasten_targetが先頭ならゲージを変えない()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1) { NextTurnCount = 42f };
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();

        calculator.Hasten(fast, characters);

        Assert.AreEqual(42f, fast.NextTurnCount);
        Assert.AreEqual(0f, slow.NextTurnCount);
    }

    // 1人しかいない(常に先頭)なら、ゲージを書き換えない
    [Test]
    public void Hasten_1人だけならゲージを変えない()
    {
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 42f };
        var characters = new List<CharacterStatus> { character };
        var calculator = new TurnOrderCalculator();

        calculator.Hasten(character, characters);

        Assert.AreEqual(42f, character.NextTurnCount);
    }

    // 書き換えたときはHastenedが1回発火する
    [Test]
    public void Hasten_書き換えたときはHastenedが1回発火する()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var count = 0;
        calculator.Hastened += () => count++;

        calculator.Hasten(slow, characters);

        Assert.AreEqual(1, count);
    }

    // targetが先頭で何もしなかったときは、Hastenedは発火しない
    [Test]
    public void Hasten_targetが先頭ならHastenedは発火しない()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var count = 0;
        calculator.Hastened += () => count++;

        calculator.Hasten(fast, characters);

        Assert.AreEqual(0, count);
    }
}
