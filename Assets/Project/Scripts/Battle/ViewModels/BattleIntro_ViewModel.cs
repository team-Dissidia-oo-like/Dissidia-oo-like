using System.Linq;
using R3;

// FieldCharacter_ParentViewへ、配置すべき味方/敵の人数を渡す薄いViewModel。
// 完了通知(NotifyIntroFinished)・完了状態(IsIntroFinished)はBattleIntroStateへそのまま中継する。
public class BattleIntro_ViewModel
{
    readonly BattleIntroState _introState;

    public BattleIntro_ViewModel(BattleMemberManager battleMemberManager, BattleIntroState introState)
    {
        _introState = introState;
        AllyCount = battleMemberManager.Characters.Count(c => c.Team == CharacterTeam.Player);
        EnemyCount = battleMemberManager.Characters.Count(c => c.Team == CharacterTeam.Enemy);
    }

    public int AllyCount { get; }
    public int EnemyCount { get; }

    public ReadOnlyReactiveProperty<bool> IsIntroFinished => _introState.IsFinished;

    // FieldCharacter_ParentViewが仮オブジェクトの配置完了時に呼ぶ
    public void NotifyIntroFinished() => _introState.NotifyFinished();
}
