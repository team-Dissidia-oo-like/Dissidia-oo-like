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

    // targetの直後に控える別キャラ(敵)が、target(味方)の出番より前にも出番を持つ場合でも、
    // 敵の「最初の出番」ではなく、targetの直後に控える出番(敵の2回目)の直後へ遅延されることを検証。
    // 初期ゲージは全員0。敵Speed30は3.33/6.67/10/13.33...、味方Speed25は4/8/12...のtickで出番が来る。
    // 遅延前: 敵(3.33), 味方(4), 敵(6.67), 味方(8), 敵(10)。味方の直後に控えるのは敵の2回目(6.67)。
    // 遅延後: 敵(3.33), 敵(6.67), 味方(6.67直後), 敵(10), 味方(6.67+4=10.67)
    [Test]
    public void Delay_NextActorActsBeforeTarget_DelaysAfterNextActorsTurnThatFollowsTarget()
    {
        var enemy = new CharacterStatus("enemy", "Enemy", null, CharacterTeam.Enemy, 30f, 0f, 0f, 1);
        var ally = new CharacterStatus("ally", "Ally", null, CharacterTeam.Player, 25f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { enemy, ally };
        var calculator = new TurnOrderCalculator();
        var before = calculator.Simulate(characters, 5);
        Assert.AreEqual(new[] { enemy, ally, enemy, ally, enemy }, before.Select(n => n.Actor).ToArray());

        calculator.Delay(ally, characters);

        var after = calculator.Simulate(characters, 5);
        Assert.AreEqual(new[] { enemy, enemy, ally, enemy, ally }, after.Select(n => n.Actor).ToArray());
    }

    // 速いキャラが複数回出番を持つ3人構成でも、targetの直後に控える別キャラ(速い敵)の
    // 該当する出番(3回目)の直後へ遅延され、その間の味方Mの出番は動かないことを検証。
    // 初期ゲージは全員0。敵E(Speed50)は2/4/6/8..、味方M(Speed30)は3.33/6.67/10..、味方T(Speed20)は5/10/15..のtickで出番が来る。
    // 遅延前: E(2), M(3.33), E(4), T(5), E(6), M(6.67)。Tの直後に控えるのはEの3回目(6)。
    // 遅延後: E(2), M(3.33), E(4), E(6), T(6直後), M(6.67)
    [Test]
    public void Delay_FastCharacterActsMultipleTimes_DelaysAfterTheTurnThatFollowsTarget()
    {
        var e = new CharacterStatus("e", "E", null, CharacterTeam.Enemy, 50f, 0f, 0f, 1);
        var m = new CharacterStatus("m", "M", null, CharacterTeam.Player, 30f, 0f, 0f, 1);
        var t = new CharacterStatus("t", "T", null, CharacterTeam.Player, 20f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { e, m, t };
        var calculator = new TurnOrderCalculator();
        var before = calculator.Simulate(characters, 6);
        Assert.AreEqual(new[] { e, m, e, t, e, m }, before.Select(n => n.Actor).ToArray());

        calculator.Delay(t, characters);

        var after = calculator.Simulate(characters, 6);
        Assert.AreEqual(new[] { e, m, e, e, t, m }, after.Select(n => n.Actor).ToArray());
    }

    // ---- Delayed(行動順遅延が起きた瞬間の通知。ticket-321) ----

    // Delayが対象のNextTurnCountを書き換えたとき、Delayedが1回だけ発火することを検証する
    [Test]
    public void Delay_WhenGaugeIsRewritten_RaisesDelayedOnce()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        calculator.Delayed += () => raisedCount++;

        calculator.Delay(fast, characters);

        Assert.AreEqual(1, raisedCount);
    }

    // Delayedは「直後」に発火する: 購読者が呼ばれた時点で、対象のNextTurnCountはすでに書き換わっていることを検証する
    [Test]
    public void Delay_RaisesDelayedAfterGaugeIsRewritten()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var gaugeBefore = fast.NextTurnCount;
        float? gaugeSeenInHandler = null;
        calculator.Delayed += () => gaugeSeenInHandler = fast.NextTurnCount;

        calculator.Delay(fast, characters);

        Assert.IsNotNull(gaugeSeenInHandler);
        Assert.AreNotEqual(gaugeBefore, gaugeSeenInHandler.Value);
        Assert.AreEqual(fast.NextTurnCount, gaugeSeenInHandler.Value);
    }

    // 対象以外のキャラが居ないため何も変えずに戻るDelayでは、Delayedが発火しないことを検証する
    [Test]
    public void Delay_WithNoOtherCharacter_DoesNotRaiseDelayed()
    {
        var character = new CharacterStatus("a", "A", null, CharacterTeam.Player, 10f, 0f, 0f, 1) { NextTurnCount = 42f };
        var characters = new List<CharacterStatus> { character };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        calculator.Delayed += () => raisedCount++;

        calculator.Delay(character, characters);

        Assert.AreEqual(0, raisedCount);
    }

    // 対象が先読みに居ない(戦闘不能で行動者候補から外れている)ため何も変えずに戻るDelayでは、Delayedが発火しないことを検証する
    [Test]
    public void Delay_WhenTargetIsNotInPreview_DoesNotRaiseDelayed()
    {
        var dead = new CharacterStatus("dead", "Dead", null, CharacterTeam.Enemy, 14f, 0f, 0f, 1);
        dead.SetCurrentHp(0);
        var alive = new CharacterStatus("alive", "Alive", null, CharacterTeam.Player, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { dead, alive };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        calculator.Delayed += () => raisedCount++;

        calculator.Delay(dead, characters);

        Assert.AreEqual(0, raisedCount);
    }

    // 対象がキャラ一覧に含まれない(先読みに現れない)場合も、何も変えないのでDelayedが発火しないことを検証する
    [Test]
    public void Delay_WhenTargetIsNotInCharacterList_DoesNotRaiseDelayed()
    {
        var a = new CharacterStatus("a", "A", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var b = new CharacterStatus("b", "B", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var outsider = new CharacterStatus("x", "X", null, CharacterTeam.Enemy, 12f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { a, b };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        calculator.Delayed += () => raisedCount++;

        calculator.Delay(outsider, characters);

        Assert.AreEqual(0, raisedCount);
    }

    // 何も変えないDelayのあとに書き換えるDelayを呼ぶと、書き換えた分(1回)だけ発火することを検証する(無変更Delayが回数に混ざらない)
    [Test]
    public void Delay_NoOpThenRealDelay_RaisesDelayedOnlyForRealDelay()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var outsider = new CharacterStatus("x", "X", null, CharacterTeam.Enemy, 12f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        calculator.Delayed += () => raisedCount++;

        calculator.Delay(outsider, characters);
        calculator.Delay(fast, characters);

        Assert.AreEqual(1, raisedCount);
    }

    // 書き換えるDelayを複数回呼ぶと、回数分だけDelayedが発火することを検証する
    [Test]
    public void Delay_CalledMultipleTimes_RaisesDelayedForEachRewrite()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        calculator.Delayed += () => raisedCount++;

        calculator.Delay(fast, characters);
        var gaugeAfterFirst = fast.NextTurnCount;
        calculator.Delay(fast, characters);

        Assert.AreNotEqual(gaugeAfterFirst, fast.NextTurnCount, "前提: 2回目のDelayも実際に書き換えている");
        Assert.AreEqual(2, raisedCount);
    }

    // 購読を解除したあとのDelayでは、Delayedが発火しない(解除した購読者が呼ばれない)ことを検証する
    [Test]
    public void Delay_AfterUnsubscribe_DoesNotRaiseDelayed()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        System.Action handler = () => raisedCount++;
        calculator.Delayed += handler;
        calculator.Delayed -= handler;

        calculator.Delay(fast, characters);

        Assert.AreEqual(0, raisedCount);
    }

    // 購読者が居なくてもDelayが例外を出さずに対象のゲージを書き換えることを検証する
    [Test]
    public void Delay_WithoutSubscribers_DoesNotThrow()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();

        Assert.DoesNotThrow(() => calculator.Delay(fast, characters));
    }

    // SimulateとAdvance(Delay以外の操作)ではDelayedが発火しないことを検証する
    [Test]
    public void SimulateAndAdvance_DoNotRaiseDelayed()
    {
        var fast = new CharacterStatus("fast", "Fast", null, CharacterTeam.Player, 15f, 0f, 0f, 1);
        var slow = new CharacterStatus("slow", "Slow", null, CharacterTeam.Enemy, 10f, 0f, 0f, 1);
        var characters = new List<CharacterStatus> { fast, slow };
        var calculator = new TurnOrderCalculator();
        var raisedCount = 0;
        calculator.Delayed += () => raisedCount++;

        calculator.Simulate(characters, 3);
        calculator.Advance(characters);

        Assert.AreEqual(0, raisedCount);
    }
}
