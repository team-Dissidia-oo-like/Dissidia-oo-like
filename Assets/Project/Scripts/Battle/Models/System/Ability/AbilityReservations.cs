using System;
using System.Collections.Generic;

// 技を選んだ時点で取る「攻撃の演出の後に再生するもの」の予約(D-227)。AbilityExecutor.Executeの戻り値。
// 反撃(Counters)と、絶対の大魔導士によるトラップの誘発(TrapTriggers。ticket-324)の2種類。
// BattleLoopは技のモーション終了後に「誘発トラップ → 反撃」の順で再生する
public class AbilityReservations
{
    public static readonly AbilityReservations Empty = new(Array.Empty<CounterReservation>(), Array.Empty<TrapTrigger>());

    public IReadOnlyList<CounterReservation> Counters { get; }  // 反撃の予約。対象の並び順
    public IReadOnlyList<TrapTrigger> TrapTriggers { get; }     // トラップ誘発の予約。対象の並び順→付いた順

    public AbilityReservations(IReadOnlyList<CounterReservation> counters, IReadOnlyList<TrapTrigger> trapTriggers = null)
    {
        Counters = counters;
        TrapTriggers = trapTriggers ?? Array.Empty<TrapTrigger>();
    }
}
