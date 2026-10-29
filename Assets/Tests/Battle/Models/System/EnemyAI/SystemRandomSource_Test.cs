using System.Collections.Generic;
using NUnit.Framework;

// 本番用乱数(SystemRandomSource)に足す NextDouble() が、0以上1未満の値を返すことを検証する。
// 根拠: Notion チケット#321「実装方針」(IRandomSourceにdouble NextDouble()を足す。0以上1未満。SystemRandomSourceはSystem.Random.NextDouble()を返す)
public class SystemRandomSource_Test
{
    const int SampleCount = 10000;

    // 何度引いても、常に0以上である
    [Test]
    public void NextDouble_常に0以上()
    {
        var random = new SystemRandomSource();

        for (var i = 0; i < SampleCount; i++)
        {
            Assert.GreaterOrEqual(random.NextDouble(), 0.0);
        }
    }

    // 何度引いても、常に1未満である(1そのものは返らない。Probability=1で必ず遅延する前提になっている)
    [Test]
    public void NextDouble_常に1未満()
    {
        var random = new SystemRandomSource();

        for (var i = 0; i < SampleCount; i++)
        {
            Assert.Less(random.NextDouble(), 1.0);
        }
    }

    // 引くたびに値が変わる(毎回同じ定数を返す実装ではない)
    [Test]
    public void NextDouble_引くたびに値が変わる()
    {
        var random = new SystemRandomSource();
        var distinct = new HashSet<double>();

        for (var i = 0; i < 100; i++)
        {
            distinct.Add(random.NextDouble());
        }

        Assert.Greater(distinct.Count, 1);
    }

    // 値が0〜1の範囲に偏らず散らばる(前半[0,0.5)と後半[0.5,1)の両方に出る)
    [Test]
    public void NextDouble_前半にも後半にも出る()
    {
        var random = new SystemRandomSource();
        var lower = 0;
        var upper = 0;

        for (var i = 0; i < SampleCount; i++)
        {
            if (random.NextDouble() < 0.5) lower++; else upper++;
        }

        Assert.Greater(lower, 0);
        Assert.Greater(upper, 0);
    }
}
