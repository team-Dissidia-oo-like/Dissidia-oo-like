using System.Linq;
using R3;

// FieldCharacter_ParentViewへ、配置すべき味方/敵の人数を渡す薄いViewModel。
// 完了通知(NotifyIntroFinished)・完了状態(IsIntroFinished)はBattleIntroStateへそのまま中継する。
public class BattleIntro_ViewModel
{
    readonly BattleIntroState _introState;

    public BattleIntro_ViewModel(BattleMemberManager battleMemberManager, BattleIntroState introState, BattleSetupData battleSetupData)
    {
        _introState = introState;
        AllyCount = battleMemberManager.Characters.Count(c => c.Team == CharacterTeam.Player);
        EnemyCount = battleMemberManager.Characters.Count(c => c.Team == CharacterTeam.Enemy);
        QuestName = battleSetupData.Mission != null ? battleSetupData.Mission.Name : string.Empty;
    }

    public int AllyCount { get; }
    public int EnemyCount { get; }

    // 演出冒頭で表示するクエスト名(Edit画面で選択されたミッション名)。
    // Edit画面を経由せず戦闘シーン単体でPlayした場合など、ミッションが未設定なら空文字になる
    public string QuestName { get; }

    public ReadOnlyReactiveProperty<bool> IsIntroFinished => _introState.IsFinished;

    // FieldCharacter_ParentViewが仮オブジェクトの配置完了時に呼ぶ
    public void NotifyIntroFinished() => _introState.NotifyFinished();
}
