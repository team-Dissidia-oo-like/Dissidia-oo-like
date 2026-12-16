// クリティカルの定数と判定(D-213・D-214)。率の求め方は StatusEffectManager.GetCriticalRate。
public static class CriticalRule
{
    public const float BaseRate = 0f;      // 基本のクリティカル率(全キャラ共通。D-215)
    public const float Multiplier = 1.5f;  // クリティカルのダメージ倍率(全キャラ共通)

    // rate(0〜1)でクリティカルかを判定する。判定は Next(100) < 率(%) の1%刻み。
    // 率が0%以下なら乱数を引かない(乱数列を固定したテストの結果を動かさないため)。randomがnullなら判定しない
    public static bool Roll(float rate, IRandomSource random)
    {
        if (random == null || rate <= 0f) return false;

        var percent = (int)System.Math.Round(System.Math.Min(rate, 1f) * 100f);
        return random.Next(100) < percent;
    }
}
