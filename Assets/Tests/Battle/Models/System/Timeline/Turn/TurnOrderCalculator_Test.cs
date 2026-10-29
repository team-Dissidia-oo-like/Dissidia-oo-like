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

    // 先頭の生存キャラ(A)のゲージがちょうどしきい値でも例外を出さず、同時到達のBが素早さの高さで先に行動し、
    // Bのゲージが減った後は待ち時間0のAが次に行動し、その後またBに戻ることを検証(ticket-300)
    [Test]
    public void Simulate_FirstCharacterAtThreshold_TieBreaksBySpeedWithoutException()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 80f, 0f, 0f, 1) { NextTurnCount = 100f };
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 120f, 0f, 0f, 1) { NextTurnCount = 100f };
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();

        IReadOnlyList<TurnNode> result = null;
        Assert.DoesNotThrow(() => result = calculator.Simulate(characters, 3));

        Assert.AreEqual(b, result[0].Actor);
        Assert.AreEqual(a, result[1].Actor);
        Assert.AreEqual(b, result[2].Actor);
    }

    // 先頭の生存キャラ(A)のゲージがしきい値を超えている(120)場合、例外を出さず待ち時間0でAが最初に行動し、
    // 次はゲージ50のBが行動することを検証(ticket-300)
    [Test]
    public void Simulate_FirstCharacterOverThreshold_ActsFirstWithoutException()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 100f, 0f, 0f, 1) { NextTurnCount = 120f };
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 100f, 0f, 0f, 1) { NextTurnCount = 50f };
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();

        IReadOnlyList<TurnNode> result = null;
        Assert.DoesNotThrow(() => result = calculator.Simulate(characters, 2));

        Assert.AreEqual(a, result[0].Actor);
        Assert.AreEqual(b, result[1].Actor);
    }

    // 素早さもゲージも同じキャラが並ぶ場合は、リストで先に並んでいる方が行動することを検証(ticket-300)
    [Test]
    public void Simulate_TieInTicksAndSpeed_ListOrderWins()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 100f, 0f, 0f, 1) { NextTurnCount = 100f };
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 100f, 0f, 0f, 1) { NextTurnCount = 100f };
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();

        var result = calculator.Simulate(characters, 1);

        Assert.AreEqual(a, result[0].Actor);
    }

    // 先頭が戦闘不能でゲージ100に達していても行動者に選ばれず、ゲージが届いている生存キャラが選ばれることを検証(ticket-300)
    [Test]
    public void Simulate_DeadFirstCharacterAtThreshold_IsNotChosen()
    {
        var dead = new CharacterStatus("dead", "Dead", null, CharacterTeam.Enemy, 200f, 0f, 0f, 1) { NextTurnCount = 100f };
        dead.SetCurrentHp(0);
        var alive = new CharacterStatus("alive", "Alive", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 100f };
        var characters = new List<CharacterStatus> { dead, alive };
        var calculator = new TurnOrderCalculator();

        IReadOnlyList<TurnNode> result = null;
        Assert.DoesNotThrow(() => result = calculator.Simulate(characters, 2));

        Assert.IsTrue(result.All(node => node.Actor == alive));
    }

    // しきい値到達済みのキャラがいても、Simulateが元のゲージを書き換えないことを検証(ticket-300)
    [Test]
    public void Simulate_FirstCharacterAtThreshold_DoesNotMutateSourceGauge()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 80f, 0f, 0f, 1) { NextTurnCount = 100f };
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 120f, 0f, 0f, 1) { NextTurnCount = 100f };
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();

        calculator.Simulate(characters, 3);

        Assert.AreEqual(100f, a.NextTurnCount, 0.001f);
        Assert.AreEqual(100f, b.NextTurnCount, 0.001f);
    }

    // 先頭の生存キャラ(A)のゲージがちょうどしきい値でも例外を出さず、素早さの高いBが行動者になり、
    // Bだけがしきい値分ゲージを消費してAのゲージは100のまま残ることを検証(ticket-300)
    [Test]
    public void Advance_FirstCharacterAtThreshold_PicksFasterCharacterWithoutException()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 80f, 0f, 0f, 1) { NextTurnCount = 100f };
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 120f, 0f, 0f, 1) { NextTurnCount = 100f };
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();

        TurnNode node = null;
        Assert.DoesNotThrow(() => node = calculator.Advance(characters));

        Assert.AreEqual(b, node.Actor);
        Assert.AreEqual(100f, a.NextTurnCount, 0.001f);
        Assert.AreEqual(0f, b.NextTurnCount, 0.001f);
    }

    // ゲージがしきい値を超えている(120)先頭のAが、待ち時間0で行動し、超過分(20)を残してゲージが減ることを検証(ticket-300)
    [Test]
    public void Advance_FirstCharacterOverThreshold_ActsAndKeepsExcessGauge()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 100f, 0f, 0f, 1) { NextTurnCount = 120f };
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 100f, 0f, 0f, 1) { NextTurnCount = 50f };
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();

        TurnNode node = null;
        Assert.DoesNotThrow(() => node = calculator.Advance(characters));

        Assert.AreEqual(a, node.Actor);
        Assert.AreEqual(20f, a.NextTurnCount, 0.001f);
        Assert.AreEqual(50f, b.NextTurnCount, 0.001f);
    }

    // 先頭が戦闘不能でゲージ100に達していても、Advanceの行動者には選ばれず生存キャラが選ばれることを検証(ticket-300)
    [Test]
    public void Advance_DeadFirstCharacterAtThreshold_IsNotChosen()
    {
        var dead = new CharacterStatus("dead", "Dead", null, CharacterTeam.Enemy, 200f, 0f, 0f, 1) { NextTurnCount = 100f };
        dead.SetCurrentHp(0);
        var alive = new CharacterStatus("alive", "Alive", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 100f };
        var characters = new List<CharacterStatus> { dead, alive };
        var calculator = new TurnOrderCalculator();

        TurnNode node = null;
        Assert.DoesNotThrow(() => node = calculator.Advance(characters));

        Assert.AreEqual(alive, node.Actor);
    }

    // 先頭の生存キャラ(B)のゲージがしきい値に達した状態でDelayを呼んでも例外を出さず、
    // 遅延後の予測ではゲージが届いているAが先に行動し、Bがその後になることを検証(ticket-300)
    [Test]
    public void Delay_FirstCharacterAtThreshold_DoesNotThrowAndDelaysTarget()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 80f, 0f, 0f, 1) { NextTurnCount = 100f };
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 120f, 0f, 0f, 1) { NextTurnCount = 100f };
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();

        Assert.DoesNotThrow(() => calculator.Delay(b, characters));

        var after = calculator.Simulate(characters, 2);
        Assert.AreEqual(a, after[0].Actor);
        Assert.AreEqual(b, after[1].Actor);
    }

    // 素早さ90の白魔導士が行動した直後に、素早さ96.1の敵を遅延しても例外が出ないことを検証(ticket-300)。
    // 初期ゲージは全員0と仮定している
    [Test]
    public void Delay_AfterWhiteMageActs_DelayingEnemy96_DoesNotThrow()
    {
        var whiteMage = new CharacterStatus("wm", "WhiteMage", null, CharacterTeam.Player, 90f, 0f, 0f, 1);
        var enemy1 = new CharacterStatus("e1", "Enemy1", null, CharacterTeam.Enemy, 96.1f, 0f, 0f, 1);
        var enemy2 = new CharacterStatus("e2", "Enemy2", null, CharacterTeam.Enemy, 150f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { whiteMage, enemy1, enemy2 };
        var calculator = new TurnOrderCalculator();
        for (int i = 0; i < 10 && calculator.Advance(characters).Actor != whiteMage; i++) { }

        Assert.DoesNotThrow(() => calculator.Delay(enemy1, characters));
    }

    // 上と同じ状況で、素早さ150の敵を遅延しても例外が出ないことを検証(ticket-300)
    [Test]
    public void Delay_AfterWhiteMageActs_DelayingEnemy150_DoesNotThrow()
    {
        var whiteMage = new CharacterStatus("wm", "WhiteMage", null, CharacterTeam.Player, 90f, 0f, 0f, 1);
        var enemy1 = new CharacterStatus("e1", "Enemy1", null, CharacterTeam.Enemy, 96.1f, 0f, 0f, 1);
        var enemy2 = new CharacterStatus("e2", "Enemy2", null, CharacterTeam.Enemy, 150f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { whiteMage, enemy1, enemy2 };
        var calculator = new TurnOrderCalculator();
        for (int i = 0; i < 10 && calculator.Advance(characters).Actor != whiteMage; i++) { }

        Assert.DoesNotThrow(() => calculator.Delay(enemy2, characters));
    }

    // ---- 行動負荷によるゲージの戻し量(ticket-327 / D-203) ----

    // 通常の負荷ではゲージを戻さない(戻し量0)
    [Test]
    public void GaugeRefund_Normalは0()
    {
        Assert.AreEqual(0f, TurnOrderCalculator.GaugeRefund(ActionLoad.Normal));
    }

    // 軽い負荷ではゲージを25戻す
    [Test]
    public void GaugeRefund_Lightは25()
    {
        Assert.AreEqual(25f, TurnOrderCalculator.GaugeRefund(ActionLoad.Light));
    }

    // 軽い負荷の戻し量の定数は25で、GaugeRefundの戻り値と一致する
    [Test]
    public void LightLoadRefund_は25でGaugeRefundのLightと一致する()
    {
        Assert.AreEqual(25f, TurnOrderCalculator.LightLoadRefund);
        Assert.AreEqual(TurnOrderCalculator.LightLoadRefund, TurnOrderCalculator.GaugeRefund(ActionLoad.Light));
    }

    // 行動直後(ゲージ0)の使用者に軽い負荷の戻し量を足すと、通常のときは後回しになる相手より先に次の手番が来る。
    // 使用者(速度10・必要ゲージあと100=10tick)と相手(速度10・ゲージ20=あと8tick)で、通常なら相手が先、25戻すと使用者(7.5tick)が先になる
    [Test]
    public void Simulate_軽い負荷で戻した使用者は通常より早く手番が来て順番が入れ替わる()
    {
        var normalUser = new CharacterStatus("u", "User", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 0f };
        var normalOther = new CharacterStatus("o", "Other", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1) { NextTurnCount = 20f };
        var lightUser = new CharacterStatus("u", "User", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 0f };
        var lightOther = new CharacterStatus("o", "Other", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1) { NextTurnCount = 20f };
        normalUser.NextTurnCount += TurnOrderCalculator.GaugeRefund(ActionLoad.Normal);
        lightUser.NextTurnCount += TurnOrderCalculator.GaugeRefund(ActionLoad.Light);
        var calculator = new TurnOrderCalculator();

        var normalResult = calculator.Simulate(new List<CharacterStatus> { normalUser, normalOther }, 1);
        var lightResult = calculator.Simulate(new List<CharacterStatus> { lightUser, lightOther }, 1);

        Assert.AreEqual(normalOther, normalResult[0].Actor);
        Assert.AreEqual(lightUser, lightResult[0].Actor);
    }
}
