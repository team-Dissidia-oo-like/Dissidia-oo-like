using System.Collections.Generic;
using NUnit.Framework;

public class TurnOrderCalculator_Test
{
    [Test]
    public void Simulate_HigherSpeedActsFirst()
    {
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 0);
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 20f, 0f, 0f, 0);
        var characters = new List<CharacterStatus> { slow, fast };

        var calculator = new TurnOrderCalculator();
        var result = calculator.Simulate(characters, 1);

        Assert.AreEqual(fast, result[0].Actor);
    }

    [Test]
    public void Simulate_DoesNotMutateSourceGauge()
    {
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 0);
        var characters = new List<CharacterStatus> { character };

        var calculator = new TurnOrderCalculator();
        calculator.Simulate(characters, 3);

        Assert.AreEqual(0f, character.NextTurnCount);
    }

    [Test]
    public void Simulate_TieBreaksByHigherSpeed()
    {
        var slowButCloser = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 0) { NextTurnCount = 90f };
        var fasterCharacter = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 20f, 0f, 0f, 0) { NextTurnCount = 80f };
        var characters = new List<CharacterStatus> { slowButCloser, fasterCharacter };

        var calculator = new TurnOrderCalculator();
        var result = calculator.Simulate(characters, 1);

        Assert.AreEqual(fasterCharacter, result[0].Actor);
    }

    [Test]
    public void Advance_ConsumesThresholdAndLeavesNoRemainder()
    {
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 120f, 0f, 0f, 0);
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
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 0);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 0);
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
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 0) { NextTurnCount = 42f };
        var characters = new List<CharacterStatus> { character };
        var calculator = new TurnOrderCalculator();

        calculator.Delay(character, characters);

        Assert.AreEqual(42f, character.NextTurnCount);
    }

    [Test]
    public void Simulate_ReturnsSequentialTurnOrderNumbers()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 20f, 0f, 0f, 0);
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 10f, 0f, 0f, 0);
        var characters = new List<CharacterStatus> { a, b };

        var calculator = new TurnOrderCalculator();
        var result = calculator.Simulate(characters, 3);

        Assert.AreEqual(3, result.Count);
        Assert.AreEqual(1, result[0].TurnOrder);
        Assert.AreEqual(2, result[1].TurnOrder);
        Assert.AreEqual(3, result[2].TurnOrder);
    }
}
