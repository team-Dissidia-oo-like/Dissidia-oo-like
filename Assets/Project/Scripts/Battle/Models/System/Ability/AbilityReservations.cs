using System;
using System.Collections.Generic;

// 技を選んだ時点で取る「攻撃の演出の後に再生するもの」の予約(D-227)。AbilityExecutor.Executeの戻り値。
// 今は反撃だけ。絶対の大魔導士によるトラップの誘発(ticket-324)を統合するときは、ここに誘発の予約の欄を足す
public class AbilityReservations
{
    public static readonly AbilityReservations Empty = new(Array.Empty<CounterReservation>());

    public IReadOnlyList<CounterReservation> Counters { get; }  // 反撃の予約。対象の並び順

    public AbilityReservations(IReadOnlyList<CounterReservation> counters)
    {
        Counters = counters;
    }
}
