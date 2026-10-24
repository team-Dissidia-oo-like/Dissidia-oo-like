using System.Collections.Generic;
using System.Linq;

// 発動条件(AbilityActivationConditionDataAsset派生)のテスト共通の組み立て処理。
// 設計書に書かれていない以下を前提にしている(実装時にずれていたらここを合わせる):
// - AbilityActivationContext のコンストラクタは
//   new AbilityActivationContext(CharacterStatus actor, AbilityDataAsset ability, IReadOnlyList<CharacterStatus> aliveOpponents, IAbilityContext abilityContext)
//   (設計書の「行動者・判定中のアビリティ・生きている相手の一覧・IAbilityContext」の順)
static class ActivationConditionTestHelper
{
    public static CharacterStatus Enemy(float attack = 0f) =>
        new CharacterStatus("enemy-actor", "行動者", null, CharacterTeam.Enemy, 10f, attack, 0f, 100);

    public static CharacterStatus Player(string id, int maxHp = 100, float defense = 0f) =>
        new CharacterStatus(id, id, null, CharacterTeam.Player, 10f, 0f, defense, maxHp);

    // 指定した属性の耐性だけを持つプレイヤー
    public static CharacterStatus PlayerWithResistance(string id, AttributeType attribute, float resistance)
    {
        var player = Player(id);
        player.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = attribute, Value = resistance },
        };
        return player;
    }

    // 最大HPと現在HPを指定したプレイヤー
    public static CharacterStatus PlayerWithHp(string id, int maxHp, int currentHp)
    {
        var player = Player(id, maxHp);
        player.SetCurrentHp(currentHp);
        return player;
    }

    public static AbilityActivationContext Context(CharacterStatus actor, AbilityDataAsset ability, params CharacterStatus[] aliveOpponents) =>
        new AbilityActivationContext(actor, ability, aliveOpponents.ToList(), new FakeAbilityContext());

    public class FakeBuffState : ICharacterBuffState
    {
        public bool HasBuff(string buffId) => false;
        public bool HasDebuff(string debuffId) => false;
        public int BuffCount => 0;
        public int DebuffCount => 0;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }

    public class FakeAbilityContext : IAbilityContext
    {
        public ICharacterBuffState Self { get; } = new FakeBuffState();
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();
        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 100;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
