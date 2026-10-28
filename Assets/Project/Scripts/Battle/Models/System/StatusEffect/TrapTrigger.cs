// 絶対の大魔導士による、トラップの誘発の予約1件ぶん。AbilityExecutorが攻撃の時点で取り、
// BattleLoopが攻撃の演出の後にTrapExecutorへ渡して発動の要求にする。
// Trapは予約を取った時点のActiveStatusEffectで、攻撃で同名のトラップが付け直されて入れ替わっても発動できる
public readonly struct TrapTrigger
{
    public readonly CharacterStatus Bearer;     // トラップが付いている敵(攻撃された対象。かばわれたときはかばったキャラ)
    public readonly ActiveStatusEffect Trap;    // 発動するトラップ

    public TrapTrigger(CharacterStatus bearer, ActiveStatusEffect trap)
    {
        Bearer = bearer;
        Trap = trap;
    }
}
