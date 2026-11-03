using System;
using System.Collections.Generic;

public class TurnOrderCalculator
{
    public const float ActionThreshold = 100f;
    const float DelayEpsilon = 0.001f;

    // 行動負荷が「軽い」アビリティを使ったとき、使用者のゲージに戻す量。次の手番までに必要なゲージが通常の75%になる
    public const float LightLoadRefund = 25f;

    // アビリティの行動負荷から、使用後に使用者のゲージへ足す量を返す。通常は0
    public static float GaugeRefund(ActionLoad load) => load == ActionLoad.Light ? LightLoadRefund : 0f;

    // 行動負荷により使用者のゲージを戻した直後に発火する(行動順が変わったことをViewへ知らせるため)。戻さなかったとき(通常)は発火しない
    public event Action GaugeRefunded;

    // アビリティの行動負荷に応じて使用者のゲージを戻す。戻し量が0(通常)のときは何もしない
    public void ApplyGaugeRefund(CharacterStatus user, ActionLoad load)
    {
        var refund = GaugeRefund(load);
        if (refund <= 0f) return;

        user.NextTurnCount += refund;
        GaugeRefunded?.Invoke();
    }

    // Delayが対象のゲージを実際に書き換えた直後に発火する(行動順が変わったことをViewへ知らせるため)。何も変えずに戻ったときは発火しない
    public event Action Delayed;

    // Hastenが対象のゲージを実際に書き換えた直後に発火する(行動順が変わったことをViewへ知らせるため)。何も変えずに戻ったときは発火しない
    public event Action Hastened;

    // characters のゲージを書き換えずに、今後 turnCount ターン分の行動順を予測する
    public IReadOnlyList<TurnNode> Simulate(IReadOnlyList<CharacterStatus> characters, int turnCount)
    {
        var gauges = CaptureGauges(characters);

        var result = new List<TurnNode>(turnCount);
        for (int turn = 1; turn <= turnCount; turn++)
        {
            int actorIndex = AdvanceToNextActor(characters, gauges);
            result.Add(new TurnNode(characters[actorIndex], turn));
            gauges[actorIndex] -= ActionThreshold;
        }
        return result;
    }

    // characters のゲージを実際に1手分進め、行動するキャラを確定させる
    public TurnNode Advance(IReadOnlyList<CharacterStatus> characters)
    {
        var gauges = CaptureGauges(characters);

        int actorIndex = AdvanceToNextActor(characters, gauges);
        for (int i = 0; i < characters.Count; i++)
        {
            characters[i].NextTurnCount = gauges[i];
        }
        characters[actorIndex].NextTurnCount -= ActionThreshold;

        return new TurnNode(characters[actorIndex], 1);
    }

    // targetの次の行動予定を、現在の行動順予測(Simulate)で1つ後ろ(直後に控える別キャラの直後)にずらす
    public void Delay(CharacterStatus target, IReadOnlyList<CharacterStatus> characters)
    {
        int previewSize = characters.Count * 4 + 4;
        var preview = Simulate(characters, previewSize);

        int targetIndex = -1;
        for (int i = 0; i < preview.Count; i++)
        {
            if (preview[i].Actor == target)
            {
                targetIndex = i;
                break;
            }
        }
        if (targetIndex < 0)
        {
            return;
        }

        CharacterStatus nextActor = null;
        int nextActorIndex = -1;
        for (int i = targetIndex + 1; i < preview.Count; i++)
        {
            if (preview[i].Actor != target)
            {
                nextActor = preview[i].Actor;
                nextActorIndex = i;
                break;
            }
        }
        if (nextActor == null)
        {
            return;
        }

        // 直後に控える別キャラが、targetの出番より前にも出番を持つ(素早い)場合、狙うのはその何回目かの出番。
        // 最初の出番までのtickだけを見ると、targetが今より前や同じ位置へずれてしまい、遅延にならない。
        // 2回目以降の出番は、最初の出番から ActionThreshold / Speed ずつ後に来る
        int nextActorTurnCount = 0;
        for (int i = 0; i <= nextActorIndex; i++)
        {
            if (preview[i].Actor == nextActor) nextActorTurnCount++;
        }
        float ticksForNext = TicksToThreshold(nextActor.Speed, nextActor.NextTurnCount)
            + (nextActorTurnCount - 1) * ActionThreshold / nextActor.Speed;
        target.NextTurnCount = ActionThreshold - target.Speed * (ticksForNext + DelayEpsilon);
        Delayed?.Invoke();
    }

    // targetの次の行動予定を、現在の行動順予測(Simulate)で1つ前(直前に控える別キャラのその出番の直前)にずらす。Delayの逆(加速)。
    // targetが既に次に行動する(予測の先頭)なら何もしない。
    // 直前の別キャラがすでにしきい値に達している(待ち0)ときは、同時到達になり素早さの比べ合いで決まるので、追い越せないことがある
    public void Hasten(CharacterStatus target, IReadOnlyList<CharacterStatus> characters)
    {
        int previewSize = characters.Count * 4 + 4;
        var preview = Simulate(characters, previewSize);

        int targetIndex = -1;
        for (int i = 0; i < preview.Count; i++)
        {
            if (preview[i].Actor == target)
            {
                targetIndex = i;
                break;
            }
        }
        if (targetIndex <= 0)
        {
            return;
        }

        // 直前の別キャラが、それより前にも出番を持つ(素早い)場合、追い越すのはその何回目かの出番(Delayと同じ数え方)
        var previousActor = preview[targetIndex - 1].Actor;
        int previousActorTurnCount = 0;
        for (int i = 0; i < targetIndex; i++)
        {
            if (preview[i].Actor == previousActor) previousActorTurnCount++;
        }
        float ticksForPrevious = TicksToThreshold(previousActor.Speed, previousActor.NextTurnCount)
            + (previousActorTurnCount - 1) * ActionThreshold / previousActor.Speed;
        target.NextTurnCount = ActionThreshold - target.Speed * Math.Max(0f, ticksForPrevious - DelayEpsilon);
        Hastened?.Invoke();
    }

    static float[] CaptureGauges(IReadOnlyList<CharacterStatus> characters)
    {
        var gauges = new float[characters.Count];
        for (int i = 0; i < characters.Count; i++)
        {
            gauges[i] = characters[i].NextTurnCount;
        }
        return gauges;
    }

    // gauges を閾値到達まで進め、最初に到達したキャラのインデックスを返す(同時到達時はSpeedが高い方を優先)。
    // 戦闘不能(IsAlive == false)のキャラは行動者候補から除外する。呼び出し元がターン進行前に
    // 両陣営とも全滅していないことを確認しているため、生存キャラが1体もいない状態では呼ばれない。
    static int AdvanceToNextActor(IReadOnlyList<CharacterStatus> characters, float[] gauges)
    {
        int actorIndex = -1;
        float minTicks = 0f;
        for (int i = 0; i < characters.Count; i++)
        {
            if (!characters[i].IsAlive) continue;

            float ticks = TicksToThreshold(characters[i].Speed, gauges[i]);
            bool isFirstCandidate = actorIndex < 0;
            bool isFaster = ticks < minTicks;
            // 最初の候補のときは比べる相手がいない(actorIndexが-1のまま)ので、同時到達の判定をしない。
            // 先頭の生存キャラがすでにしきい値に達していて待ち時間が0になるときに、characters[-1]を読んで例外になっていた
            bool isTieButHigherSpeed = !isFirstCandidate && ticks == minTicks && characters[i].Speed > characters[actorIndex].Speed;
            if (isFirstCandidate || isFaster || isTieButHigherSpeed)
            {
                minTicks = ticks;
                actorIndex = i;
            }
        }

        for (int i = 0; i < characters.Count; i++)
        {
            gauges[i] += characters[i].Speed * minTicks;
        }

        return actorIndex;
    }

    static float TicksToThreshold(float speed, float gauge)
    {
        float remaining = ActionThreshold - gauge;
        return remaining <= 0f ? 0f : remaining / speed;
    }
}
