using System.Collections.Generic;
using System.Linq;

// BattleMemberManagerの敵(Team==Enemy)一覧を、PartyIndex順にViewへ渡す薄いViewModel。AllyStatus_ViewModelと対称。
public class EnemyStatus_ViewModel
{
    public EnemyStatus_ViewModel(BattleMemberManager battleMemberManager)
    {
        Enemies = battleMemberManager.Characters
            .Where(c => c.Team == CharacterTeam.Enemy)
            .OrderBy(c => c.PartyIndex)
            .ToList();
    }

    // 表示対象の敵一覧(PartyIndex順)
    public IReadOnlyList<CharacterStatus> Enemies { get; }
}
