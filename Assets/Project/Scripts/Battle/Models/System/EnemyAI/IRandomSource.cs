// 敵AIが等確率で1つ選ぶための乱数。テストでは結果を固定した実装に差し替える
public interface IRandomSource
{
    // 0以上maxExclusive未満の添字を返す
    int Next(int maxExclusive);
}

// 本番用。System.Randomをそのまま使う(Model層をUnityEngine.Randomに依存させないため)
public class SystemRandomSource : IRandomSource
{
    readonly System.Random _random = new();

    public int Next(int maxExclusive) => _random.Next(maxExclusive);
}
