using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class TurnOrderCalculator_Test
{
    // NOTE: maxHpは0ではなく1以上を指定すること。0だとコンストラクタ直後にIsAlive==falseとなり、
    // AdvanceToNextActorの戦闘不能除外(#142)によって候補から外れてしまうため。

    [Test]
    public void Simulate_HigherSpeedActsFirst()
    {
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 20f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { slow, fast };

        var calculator = new TurnOrderCalculator();
        var result = calculator.Simulate(characters, 1);

        Assert.AreEqual(fast, result[0].Actor);
    }

    [Test]
    public void Simulate_DoesNotMutateSourceGauge()
    {
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { character };

        var calculator = new TurnOrderCalculator();
        calculator.Simulate(characters, 3);

        Assert.AreEqual(0f, character.NextTurnCount);
    }

    [Test]
    public void Simulate_TieBreaksByHigherSpeed()
    {
        var slowButCloser = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 90f };
        var fasterCharacter = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 20f, 0f, 0f, 1) { NextTurnCount = 80f };
        var characters = new List<CharacterStatus> { slowButCloser, fasterCharacter };

        var calculator = new TurnOrderCalculator();
        var result = calculator.Simulate(characters, 1);

        Assert.AreEqual(fasterCharacter, result[0].Actor);
    }

    [Test]
    public void Advance_ConsumesThresholdAndLeavesNoRemainder()
    {
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 120f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { character };

        var calculator = new TurnOrderCalculator();
        var node = calculator.Advance(characters);

        Assert.AreEqual(character, node.Actor);
        Assert.AreEqual(0f, character.NextTurnCount, 0.001f);
    }

    [Test]
    public void Delay_SwapsTargetWithNextScheduledActor()
    {
        // 速度比が2倍だと同キャラが連続で2回行動する枠が生まれてしまうため、
        // 最初の2枠で異なるキャラが1回ずつ行動する速度比(15:10)を選んでいる
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var before = calculator.Simulate(characters, 2);
        Assert.AreEqual(fast, before[0].Actor);
        Assert.AreEqual(slow, before[1].Actor);

        calculator.Delay(fast, characters);

        var after = calculator.Simulate(characters, 2);
        Assert.AreEqual(slow, after[0].Actor);
        Assert.AreEqual(fast, after[1].Actor);
    }

    [Test]
    public void Delay_WithNoOtherCharacter_DoesNotChangeGauge()
    {
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 42f };
        var characters = new List<CharacterStatus> { character };
        var calculator = new TurnOrderCalculator();

        calculator.Delay(character, characters);

        Assert.AreEqual(42f, character.NextTurnCount);
    }

    [Test]
    public void Simulate_ReturnsSequentialTurnOrderNumbers()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 20f, 0f, 0f, 1);
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { a, b };

        var calculator = new TurnOrderCalculator();
        var result = calculator.Simulate(characters, 3);

        Assert.AreEqual(3, result.Count);
        Assert.AreEqual(1, result[0].TurnOrder);
        Assert.AreEqual(2, result[1].TurnOrder);
        Assert.AreEqual(3, result[2].TurnOrder);
    }

    // 戦闘不能(IsAlive == false)のキャラが、本来ならゲージ的に最速で行動できる状況でも
    // Simulateの行動順予測から除外されることを検証(#142)
    [Test]
    public void Simulate_ExcludesDeadCharacterFromTurnOrder()
    {
        var dead = new CharacterStatus("dead", "Dead", null, CharacterTeam.Enemy, 100f, 0f, 0f, 1);
        dead.SetCurrentHp(0);
        var alive = new CharacterStatus("alive", "Alive", null, CharacterTeam.Player, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { dead, alive };

        var calculator = new TurnOrderCalculator();
        var result = calculator.Simulate(characters, 3);

        Assert.IsTrue(result.All(node => node.Actor == alive));
    }

    // 戦闘不能のキャラをAdvanceの行動者候補から除外し、生存しているキャラを行動者として確定させることを検証(#142)
    [Test]
    public void Advance_ExcludesDeadCharacterAndPicksAliveActor()
    {
        var dead = new CharacterStatus("dead", "Dead", null, CharacterTeam.Enemy, 100f, 0f, 0f, 1);
        dead.SetCurrentHp(0);
        var alive = new CharacterStatus("alive", "Alive", null, CharacterTeam.Player, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { dead, alive };

        var calculator = new TurnOrderCalculator();
        var node = calculator.Advance(characters);

        Assert.AreEqual(alive, node.Actor);
    }

    // Delayが内部で使うSimulateのプレビューも戦闘不能キャラを除外するため、
    // targetの直後に戦闘不能キャラが挟まっていても、その次に控える生存キャラの直後に遅延されることを検証(#142)
    [Test]
    public void Delay_SkipsDeadNextCandidate()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var deadMid = new CharacterStatus("deadMid", "DeadMid", null, CharacterTeam.Enemy, 14f, 0f, 0f, 1);
        deadMid.SetCurrentHp(0);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, deadMid, slow };
        var calculator = new TurnOrderCalculator();

        calculator.Delay(fast, characters);

        var after = calculator.Simulate(characters, 2);
        Assert.AreEqual(slow, after[0].Actor);
        Assert.AreEqual(fast, after[1].Actor);
    }
}
