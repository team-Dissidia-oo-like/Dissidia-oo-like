// 反撃1件ぶんの予約。AbilityExecutor.Executeが技を選んだ時点で取り、BattleLoopが攻撃の演出の後に再生する(D-227)。
// 再生の直前に、反撃する者と攻撃者の生死を見る(D-232)
public readonly struct CounterReservation
{
    public readonly CharacterStatus Counterer;  // 反撃する者(攻撃を受けた者。かばわれたときはかばったキャラ)
    public readonly CharacterStatus Attacker;   // 攻撃者(反撃の狙う相手)
    public readonly AbilityDataAsset Ability;   // 反撃のアビリティ(反撃の構えが指すもの)

    public CounterReservation(CharacterStatus counterer, CharacterStatus attacker, AbilityDataAsset ability)
    {
        Counterer = counterer;
        Attacker = attacker;
        Ability = ability;
    }
}
