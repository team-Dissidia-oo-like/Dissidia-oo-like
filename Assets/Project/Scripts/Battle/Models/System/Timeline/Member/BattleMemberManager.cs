using System.Collections.Generic;

public class BattleMemberManager
{
    public BattleMemberManager(BattleSetupData battleSetupData)
    {
        _battleSetupData = battleSetupData;
        _characters = BuildCharacters(battleSetupData);
    }
    readonly BattleSetupData _battleSetupData;
    readonly List<CharacterStatus> _characters;

    public IReadOnlyList<CharacterStatus> Characters => _characters;

    static List<CharacterStatus> BuildCharacters(BattleSetupData battleSetupData)
    {
        var characters = new List<CharacterStatus>();
        foreach (var player in battleSetupData.Players)
        {
            characters.Add(new CharacterStatus(player._playerData.Id, player._playerData.Name, player._playerData.Icon, CharacterTeam.Player, player._playerData.Speed, player._playerData.Attack, player._playerData.Defense, player._playerData.HP)
            {
                AttributeResistance = player._playerData.AttributeResistance,
                AttackTypeResistance = player._playerData.AttackTypeResistance,
                Abilities = player._playerData.Abilities,
                PartyIndex = player._position,
            });
        }
        foreach (var enemy in battleSetupData.Enemies)
        {
            characters.Add(new CharacterStatus(enemy._enemyData.Id, enemy._enemyData.Name, enemy._enemyData.Icon, CharacterTeam.Enemy, enemy._enemyData.Speed, enemy._enemyData.Attack, enemy._enemyData.Defense, enemy._enemyData.HP)
            {
                AttributeResistance = enemy._enemyData.AttributeResistance,
                AttackTypeResistance = enemy._enemyData.AttackTypeResistance,
                Abilities = enemy._enemyData.Abilities,
                PartyIndex = enemy._position,
                HpStopper = CreateHpStopper(enemy._enemyData.HpStopper),
            });
        }
        return characters;
    }

    // HpStopperSettingのReleaseConditionが未設定(null)ならnullを返し、「この敵にはHPストッパーが無い」ことを表す。
    // 設定済みならStopHp・ReleaseCondition・ReleaseMessageを渡してHpStopperを生成する
    static HpStopper CreateHpStopper(HpStopperSetting setting) =>
        setting.ReleaseCondition == null ? null : new HpStopper(setting.StopHp, setting.ReleaseCondition, setting.ReleaseMessage);
}
