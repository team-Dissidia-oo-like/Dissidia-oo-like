using System.Collections.Generic;

// 手番の終わりに、行動したキャラが加速(HastensOnOwnTurnEnd)を持っていれば、次の行動順を1つ上げる。
// BattleLoopがTurnManager.EndTurn(持続ターンの消化)より前に呼ぶ。後だと、付いている最後の手番で加速が先に消えて上がらない
public static class TurnEndHastenExecutor
{
    // 上げたらtrue。倒れている・加速を持っていないならfalse。加速が複数付いていても上げるのは1つだけ
    public static bool Apply(CharacterStatus actor, StatusEffectManager statusEffectManager, TurnOrderCalculator turnOrderCalculator, IReadOnlyList<CharacterStatus> characters)
    {
        if (actor == null || !actor.IsAlive) return false;
        if (statusEffectManager == null || turnOrderCalculator == null) return false;
        if (!statusEffectManager.HastensOnOwnTurnEnd(actor.Id)) return false;

        turnOrderCalculator.Hasten(actor, characters);
        return true;
    }
}
