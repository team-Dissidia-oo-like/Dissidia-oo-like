using System.Collections.Generic;
using System.Linq;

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
                AttributeResistance = new List<AttributeTypeResistanceEntry>(player._playerData.AttributeResistance), // デバフでの増減がマスターのアセットに及ばないようコピーする
                AttackTypeResistance = player._playerData.AttackTypeResistance,
                Abilities = player._playerData.Abilities,
                SpecialParameters = player._playerData.SpecialParameters,
                ModelPrefab = player._playerData.ModelPrefab,
                PartyIndex = player._position,
            });
        }
        foreach (var enemy in battleSetupData.Enemies)
        {
            // 段階式ストッパー: 先頭の段をHpStopper(現在アクティブ)、残りをHpStopperQueue(未着火の控え)に振り分ける
            var stopperStages = CreateHpStopperStages(enemy._enemyData.HpStoppers);
            characters.Add(new CharacterStatus(enemy._enemyData.Id, enemy._enemyData.Name, enemy._enemyData.Icon, CharacterTeam.Enemy, enemy._enemyData.Speed, enemy._enemyData.Attack, enemy._enemyData.Defense, enemy._enemyData.HP)
            {
                AttributeResistance = new List<AttributeTypeResistanceEntry>(enemy._enemyData.AttributeResistance), // デバフでの増減がマスターのアセットに及ばないようコピーする
                AttackTypeResistance = enemy._enemyData.AttackTypeResistance,
                Abilities = enemy._enemyData.Abilities,
                SpecialParameters = enemy._enemyData.SpecialParameters,
                ModelPrefab = enemy._enemyData.ModelPrefab,
                PartyIndex = enemy._position,
                HpStopper = stopperStages.Count > 0 ? stopperStages.Dequeue() : null,
                HpStopperQueue = stopperStages,
            });
        }
        return characters;
    }

    // HpStopperSettingのリストから、解除条件が1つも無い(空、またはnullの要素しか無い)要素を除いた各段をHpStopperへ変換し、
    // 設定順(=段階の発動順)のままQueueへ積んで返す。段の番号は除く前のリストでの位置(敵AIの発動条件が見る。D-286)
    static Queue<HpStopper> CreateHpStopperStages(List<HpStopperSetting> settings)
    {
        var stages = new Queue<HpStopper>();
        for (var i = 0; i < settings.Count; i++)
        {
            var setting = settings[i];
            if (setting?.ReleaseConditions == null || !setting.ReleaseConditions.Any(c => c != null)) continue;
            stages.Enqueue(new HpStopper(setting.StopHp, setting.ReleaseConditions, setting.ActivationMessage, setting.ReleaseMessage,
                setting.DefenseMultiplier, i));
        }
        return stages;
    }
}
