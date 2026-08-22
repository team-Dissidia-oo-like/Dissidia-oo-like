using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;

public enum BattleResult
{
    PlayerVictory,
    EnemyVictory,
}

// TurnManagerを実際に周回させ、いずれかの陣営が全滅するまでターンを進行させる。
// バフ・デバフの発動やアビリティ実行はまだ無く、ターン進行の骨組みのみを担う。
public class BattleLoop
{
    public BattleLoop(TurnManager turnManager, BattleMemberManager battleMemberManager)
    {
        _turnManager = turnManager;
        _characters = battleMemberManager.Characters;
    }

    readonly TurnManager _turnManager;
    readonly IReadOnlyList<CharacterStatus> _characters;

    public async UniTask<BattleResult> RunAsync(CancellationToken cancellation)
    {
        while (true)
        {
            if (TryGetResult(out var result))
            {
                return result;
            }

            var actor = _turnManager.AdvanceTurn();
            _turnManager.EndTurn(actor);

            await UniTask.Yield(cancellation);
        }
    }

    bool TryGetResult(out BattleResult result)
    {
        if (_characters.Where(c => c.Team == CharacterTeam.Enemy).All(c => !c.IsAlive))
        {
            result = BattleResult.PlayerVictory;
            return true;
        }
        if (_characters.Where(c => c.Team == CharacterTeam.Player).All(c => !c.IsAlive))
        {
            result = BattleResult.EnemyVictory;
            return true;
        }
        result = default;
        return false;
    }
}
