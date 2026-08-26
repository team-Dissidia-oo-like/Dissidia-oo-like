using System.Collections.Generic;
using System.Linq;

// BattleMemberManagerの味方(Team==Player)一覧を、PartyIndex順にViewへ渡す薄いViewModel。
// パーティ構成自体はバトル中不変のため、Turn_ViewModelのようにリスト自体をReactiveにする必要はない。
// 個々のHP変動はCharacterStatus.CurrentHpをView側が直接購読して反映する。
public class AllyStatus_ViewModel
{
    public AllyStatus_ViewModel(BattleMemberManager battleMemberManager)
    {
        Allies = battleMemberManager.Characters
            .Where(c => c.Team == CharacterTeam.Player)
            .OrderBy(c => c.PartyIndex)
            .ToList();
    }

    // 表示対象の味方一覧(Editor配置スロット順)
    public IReadOnlyList<CharacterStatus> Allies { get; }
}
