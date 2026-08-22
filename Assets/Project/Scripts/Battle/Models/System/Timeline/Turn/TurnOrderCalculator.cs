using System.Collections.Generic;

public class TurnOrderCalculator
{
    public const float ActionThreshold = 100f;
    const float DelayEpsilon = 0.001f;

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
        for (int i = targetIndex + 1; i < preview.Count; i++)
        {
            if (preview[i].Actor != target)
            {
                nextActor = preview[i].Actor;
                break;
            }
        }
        if (nextActor == null)
        {
            return;
        }

        float ticksForNext = TicksToThreshold(nextActor.Speed, nextActor.NextTurnCount);
        target.NextTurnCount = ActionThreshold - target.Speed * (ticksForNext + DelayEpsilon);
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

    // gauges を閾値到達まで進め、最初に到達したキャラのインデックスを返す(同時到達時はSpeedが高い方を優先)
    static int AdvanceToNextActor(IReadOnlyList<CharacterStatus> characters, float[] gauges)
    {
        int actorIndex = 0;
        float minTicks = TicksToThreshold(characters[0].Speed, gauges[0]);
        for (int i = 1; i < characters.Count; i++)
        {
            float ticks = TicksToThreshold(characters[i].Speed, gauges[i]);
            bool isFaster = ticks < minTicks;
            bool isTieButHigherSpeed = ticks == minTicks && characters[i].Speed > characters[actorIndex].Speed;
            if (isFaster || isTieButHigherSpeed)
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
