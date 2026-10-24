using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// アビリティの使用回数・大地の魔力のテストが共有する、実際の戦闘と同じ前提の戦闘一式。
// 味方2人(使用者Players[0]・味方Players[1])と敵2体を用意し、全員が実在して生存している(HP>0)ことをここで確かめる。
// 全員のAttackはattack引数、Defenseはdefense引数。Execute/Remaining/Contextは、本番のBattleLoopと同じく
// 戦闘ごとに1つのAbilityUseManager(UseManager)を渡す形で呼ぶ。
//
// 設計書(Spec-Documents ticket/330: システム/アビリティ実行.md「使用回数」・設計判断/アビリティ実行.md D-204〜D-210)から
// 決めきれず、こう仮定した点:
// - AbilityUseManager は引数なしで new できる(戦闘ごとに作られる)
// - AbilityDataAsset.MaxUses は int の public フィールド(0=無制限)
// - AbilityExecutor.Execute と AbilityContext のコンストラクタは、AbilityUseManager を abilityUseManager という名前の
//   省略可能な引数で受け取る(省略=null=数えない)
// - IAbilityContext.GetSelfRemainingUses(AbilityDataAsset) は使用者の残り回数を返す(int?相当。無制限はnullまたは0以外を返さない前提は置かない)
public class AbilityUseTestFixture
{
    public readonly List<Object> Created = new();
    public StatusEffectManager StatusEffectManager;
    public SpecialParameterManager SpecialParameterManager;
    public TurnOrderCalculator TurnOrderCalculator;
    public AbilityMotionState AbilityMotionState;
    public AbilityUseManager UseManager;
    public IReadOnlyList<CharacterStatus> Characters;
    public List<CharacterStatus> Players;
    public List<CharacterStatus> Enemies;
    public AbilityMotionRequest? Received;

    // 使用者(味方の先頭)
    public CharacterStatus User => Players[0];
    // 使用者以外の味方
    public CharacterStatus Ally => Players[1];

    public AbilityUseTestFixture(float attack = 100f, float defense = 0f)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < 2; i++)
        {
            var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            asset.Name = $"Player{i}";
            asset.Speed = 10f;
            asset.HP = 100;
            asset.Attack = attack;
            asset.Defense = defense;
            EnsureId(asset);
            Created.Add(asset);
            playerPairs.Add(new PlayerDataPositionPair(asset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < 2; i++)
        {
            var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            asset.Name = $"Enemy{i}";
            asset.Speed = 10f;
            asset.HP = 100;
            asset.Attack = attack;
            asset.Defense = defense;
            EnsureId(asset);
            Created.Add(asset);
            enemyPairs.Add(new EnemyDataPositionPair(asset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        TurnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, TurnOrderCalculator);
        StatusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        SpecialParameterManager = new SpecialParameterManager();
        UseManager = new AbilityUseManager();
        AbilityMotionState = new AbilityMotionState();
        AbilityMotionState.OnMotionRequested.Subscribe(r => Received = r);

        Characters = battleMemberManager.Characters;
        Players = Characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        Enemies = Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();

        // 使用者・対象が実在し、生存しているHPであることを確かめる(HP0の戦闘不能キャラが対象/使用者になっていないこと)
        Assert.AreEqual(2, Players.Count, "味方が2人いること");
        Assert.AreEqual(2, Enemies.Count, "敵が2体いること");
        foreach (var character in Characters)
        {
            Assert.IsNotNull(character);
            character.SetCurrentHp(100);
            Assert.IsTrue(character.IsAlive, $"{character.Name} は生存しているHPであること");
            Assert.AreEqual(100, character.CurrentHp.CurrentValue);
        }
    }

    // 後始末。生成したScriptableObjectをすべて破棄する
    public void Dispose()
    {
        foreach (var obj in Created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        Created.Clear();
    }

    public AbilityDataAsset CreateAbility(
        string name,
        int maxUses = 0,
        AbilityTarget target = AbilityTarget.Single,
        float power = 0f,
        int attackCount = 1,
        AbilityEffectType effectType = AbilityEffectType.Damage)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = name;
        ability.MaxUses = maxUses;
        ability.Target = target;
        ability.Power = power;
        ability.AttackCount = attackCount;
        ability.EffectType = effectType;
        Created.Add(ability);
        return ability;
    }

    public BuffDataAsset CreateBuff(string name)
    {
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = name;
        buff.DurationTurns = 3;
        buff.Frame = EffectFrame.Silver;
        EnsureStatusEffectId(buff);
        Created.Add(buff);
        return buff;
    }

    // OnValidateはCreateInstanceでは自動実行されずIdが空のままになるため、明示的に採番する
    public static void EnsureStatusEffectId(StatusEffectDataAsset asset)
    {
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // user(省略時は味方の使用者)がabilityを使う。target省略時は敵の先頭。passUseManagerをfalseにするとAbilityUseManagerを渡さない
    public void Execute(AbilityDataAsset ability, CharacterStatus user = null, CharacterStatus target = null, bool passUseManager = true)
    {
        user ??= User;
        target ??= user.Team == CharacterTeam.Player ? Enemies[0] : Players[0];
        Assert.IsTrue(user.IsAlive, "使用者が生存していること");
        Assert.IsTrue(target.IsAlive, "対象が生存していること");
        AbilityExecutor.Execute(
            ability, user, Characters, StatusEffectManager, SpecialParameterManager, TurnOrderCalculator, AbilityMotionState,
            selectedTarget: target,
            abilityUseManager: passUseManager ? UseManager : null);
    }

    public void ExecuteTimes(AbilityDataAsset ability, int times, CharacterStatus user = null)
    {
        for (var i = 0; i < times; i++)
        {
            Execute(ability, user);
        }
    }

    // 戦闘中の使用者の状態から組み立てた、使用回数入りのIAbilityContext(BattleLoopがメニュー・敵AIに渡すものと同じ作り)
    public AbilityContext Context(CharacterStatus user = null) =>
        new AbilityContext(user ?? User, Characters, StatusEffectManager, SpecialParameterManager, abilityUseManager: UseManager);

    public int? Remaining(AbilityDataAsset ability, CharacterStatus user = null) => Context(user).GetSelfRemainingUses(ability);

    public bool IsUsable(AbilityDataAsset ability, CharacterStatus user = null) => ability.IsUsable(Context(user));

    // 直近のExecuteで要求されたモーションの、hitIndexヒット目・targetIndex番目の対象のダメージ(回復量)
    public int Damage(int hitIndex = 0, int targetIndex = 0) => Received.Value.Hits[hitIndex].TargetDamages[targetIndex].Damage;

    public bool HasEffect(CharacterStatus character, StatusEffectDataAsset effect) =>
        StatusEffectManager.GetActiveEffects(character.Id).Any(e => e.Asset == effect);

    public void Apply(CharacterStatus character, StatusEffectDataAsset effect)
    {
        Assert.IsTrue(StatusEffectManager.TryApply(character.Id, effect, character), "事前条件として効果が付与できること");
    }
}
