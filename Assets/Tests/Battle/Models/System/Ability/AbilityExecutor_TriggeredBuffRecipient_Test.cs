using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// アビリティ自身が付けるバフ(TriggeredBuffs)の付き先を AbilityDataAsset.TriggeredBuffRecipient で選ぶことの検証。
// 根拠: Spec-Documents システム/アビリティ実行.md(登場クラス AbilityDataAsset・BuffRecipient・AbilityExecutor、テストで保証されている挙動)、
//       設計判断/アビリティ実行.md D-191(付き先はデータで選ぶ。Self が既定、AlliesExceptSelf は使った本人以外の生きている味方全員。Source はどちらも使った本人)
// 設計書から決めきれず、こう仮定した点:
// - TriggeredBuffRecipient は AbilityDataAsset の public フィールド(BuffRecipient 型)で、他の設定値(Target 等)と同じく直接代入できる
// - BuffRecipient は列挙型(Self / AlliesExceptSelf)
public class AbilityExecutor_TriggeredBuffRecipient_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _user;          // 技を使う味方(並びの真ん中に置き、「先頭以外」を飛ばす実装と区別できるようにする)
    List<CharacterStatus> _others;  // 使った本人以外の味方
    CharacterStatus _enemy;
    IReadOnlyList<CharacterStatus> _characters;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext(allyCount: 3, userIndex: 1);
        _abilityMotionState = new AbilityMotionState();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // ---- 既定値 ----

    // 新しく作ったアビリティの付き先は、既定で使った本人(Self)
    [Test]
    public void TriggeredBuffRecipient_既定はSelf()
    {
        var ability = CreateAbility();

        Assert.AreEqual(BuffRecipient.Self, ability.TriggeredBuffRecipient);
    }

    // ---- Self ----

    // Self では、バフは使った本人に付く
    [Test]
    public void Execute_Selfでは使った本人に付く()
    {
        var ability = CreateAbility(BuffRecipient.Self, CreateBuff("加速"));

        Execute(ability);

        Assert.IsTrue(HasEffect(_user, "加速"));
    }

    // Self では、使った本人以外の味方にも敵にも付かない
    [Test]
    public void Execute_Selfでは使った本人以外には付かない()
    {
        var ability = CreateAbility(BuffRecipient.Self, CreateBuff("加速"));

        Execute(ability);

        Assert.IsFalse(_others.Any(o => HasEffect(o, "加速")), "使った本人以外の味方に付いている");
        Assert.IsFalse(HasEffect(_enemy, "加速"), "敵に付いている");
    }

    // Self で付いたバフの付けたキャラ(Source)は使った本人
    [Test]
    public void Execute_Selfで付いたバフのSourceは使った本人()
    {
        var ability = CreateAbility(BuffRecipient.Self, CreateBuff("加速"));

        Execute(ability);

        Assert.AreSame(_user, _statusEffectManager.GetActiveEffects(_user.Id).Single(e => e.Name == "加速").Source);
    }

    // ---- AlliesExceptSelf ----

    // AlliesExceptSelf では、使った本人以外の生きている味方全員に付く
    [Test]
    public void Execute_AlliesExceptSelfでは使った本人以外の味方全員に付く()
    {
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        Assert.IsTrue(_others.All(o => HasEffect(o, "かばう")));
    }

    // AlliesExceptSelf では、使った本人には付かない
    [Test]
    public void Execute_AlliesExceptSelfでは使った本人には付かない()
    {
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        Assert.IsFalse(HasEffect(_user, "かばう"));
    }

    // AlliesExceptSelf では、敵には付かない(「味方」なので)
    [Test]
    public void Execute_AlliesExceptSelfでは敵には付かない()
    {
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        Assert.IsFalse(HasEffect(_enemy, "かばう"));
    }

    // AlliesExceptSelf で各味方に付いたバフの付けたキャラ(Source)は、どれも使った本人
    [Test]
    public void Execute_AlliesExceptSelfで付いたバフのSourceはどれも使った本人()
    {
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        foreach (var other in _others)
        {
            Assert.AreSame(_user, _statusEffectManager.GetActiveEffects(other.Id).Single(e => e.Name == "かばう").Source, $"{other.Name} のSourceが使った本人でない");
        }
    }

    // AlliesExceptSelf では、戦闘不能の味方には付かない
    [Test]
    public void Execute_AlliesExceptSelfでは戦闘不能の味方には付かない()
    {
        _others[0].SetCurrentHp(0);
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        Assert.IsFalse(HasEffect(_others[0], "かばう"));
    }

    // AlliesExceptSelf で一部の味方が戦闘不能でも、生きている他の味方には付く
    [Test]
    public void Execute_AlliesExceptSelfで一部が戦闘不能でも生きている味方には付く()
    {
        _others[0].SetCurrentHp(0);
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        Assert.IsTrue(HasEffect(_others[1], "かばう"));
    }

    // AlliesExceptSelf で使った本人以外の味方が全員戦闘不能なら、誰にも付かない(使った本人に代わりに付くこともない)
    [Test]
    public void Execute_AlliesExceptSelfで他の味方が全員戦闘不能なら誰にも付かない()
    {
        foreach (var other in _others)
        {
            other.SetCurrentHp(0);
        }
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        Assert.IsFalse(_characters.Any(c => HasEffect(c, "かばう")));
    }

    // AlliesExceptSelf で TriggeredBuffs が複数あれば、各味方にすべて付く
    [Test]
    public void Execute_AlliesExceptSelfでバフが複数あれば各味方にすべて付く()
    {
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"), CreateBuff("加速"));

        Execute(ability);

        Assert.IsTrue(_others.All(o => HasEffect(o, "かばう") && HasEffect(o, "加速")));
    }

    // AlliesExceptSelf のバフは、モーションを待たずに Execute の直後に付いている(追加効果と違い遅れない)
    [Test]
    public void Execute_AlliesExceptSelfのバフはモーションを待たずに付く()
    {
        var ability = CreateAbility(BuffRecipient.AlliesExceptSelf, CreateCoverBuff("かばう"));

        Execute(ability);

        // NotifyHit / NotifyAdditionalEffect / NotifyMotionFinished をどれも呼ばずに確かめる
        Assert.IsTrue(HasEffect(_others[0], "かばう"));
    }

    // ---- AllAllies(チケット#317: 使った本人を含む、生きている味方全員) ----

    // AllAllies では、使った本人に付く
    [Test]
    public void Execute_AllAlliesでは使った本人に付く()
    {
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        Assert.IsTrue(HasEffect(_user, "風の恵み"));
    }

    // AllAllies では、使った本人以外の味方全員にも付く
    [Test]
    public void Execute_AllAlliesでは使った本人以外の味方全員にも付く()
    {
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        Assert.IsTrue(_others.All(o => HasEffect(o, "風の恵み")));
    }

    // AllAllies では、敵には付かない
    [Test]
    public void Execute_AllAlliesでは敵には付かない()
    {
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        Assert.IsFalse(HasEffect(_enemy, "風の恵み"));
    }

    // AllAllies で各味方(使った本人を含む)に付いたバフの付けたキャラ(Source)は、どれも使った本人
    [Test]
    public void Execute_AllAlliesで付いたバフのSourceはどれも使った本人()
    {
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        foreach (var ally in _characters.Where(c => c.Team == CharacterTeam.Player))
        {
            Assert.AreSame(_user, _statusEffectManager.GetActiveEffects(ally.Id).Single(e => e.Name == "風の恵み").Source, $"{ally.Name} のSourceが使った本人でない");
        }
    }

    // AllAllies では、戦闘不能の味方には付かない
    [Test]
    public void Execute_AllAlliesでは戦闘不能の味方には付かない()
    {
        _others[0].SetCurrentHp(0);
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        Assert.IsFalse(HasEffect(_others[0], "風の恵み"));
    }

    // AllAllies で一部の味方が戦闘不能でも、使った本人と生きている他の味方には付く
    [Test]
    public void Execute_AllAlliesで一部が戦闘不能でも生きている味方と本人には付く()
    {
        _others[0].SetCurrentHp(0);
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        Assert.IsTrue(HasEffect(_user, "風の恵み"));
        Assert.IsTrue(HasEffect(_others[1], "風の恵み"));
    }

    // AllAllies で使った本人以外が全員戦闘不能でも、使った本人には付く
    [Test]
    public void Execute_AllAlliesで他の味方が全員戦闘不能でも本人には付く()
    {
        foreach (var other in _others)
        {
            other.SetCurrentHp(0);
        }
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        Assert.IsTrue(HasEffect(_user, "風の恵み"));
    }

    // AllAllies のバフは、モーションを待たずに Execute の直後に付いている
    [Test]
    public void Execute_AllAlliesのバフはモーションを待たずに付く()
    {
        var ability = CreateAbility(BuffRecipient.AllAllies, CreateBuff("風の恵み"));

        Execute(ability);

        Assert.IsTrue(HasEffect(_others[0], "風の恵み"));
    }

    // 既存の値の番号は変えない(シリアライズ済みassetを壊さないため。AllAllies は末尾の 2)
    [Test]
    public void BuffRecipient_既存の値の番号は変わらずAllAlliesは2()
    {
        Assert.AreEqual(0, (int)BuffRecipient.Self);
        Assert.AreEqual(1, (int)BuffRecipient.AlliesExceptSelf);
        Assert.AreEqual(2, (int)BuffRecipient.AllAllies);
    }

    // ---- helpers ----

    void Execute(AbilityDataAsset ability) =>
        AbilityExecutor.Execute(ability, _user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, _enemy);

    bool HasEffect(CharacterStatus character, string name) =>
        _statusEffectManager.GetActiveEffects(character.Id).Any(e => e.Name == name);

    AbilityDataAsset CreateAbility()
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Name = "回転斬り";
        asset.Power = 10f;
        asset.AttackCount = 1;
        asset.Target = AbilityTarget.Single;
        _created.Add(asset);
        return asset;
    }

    AbilityDataAsset CreateAbility(BuffRecipient recipient, params BuffDataAsset[] buffs)
    {
        var asset = CreateAbility();
        asset.TriggeredBuffs = buffs;
        asset.TriggeredBuffRecipient = recipient;
        return asset;
    }

    BuffDataAsset CreateBuff(string name) => CreateBuff(name, BuffCategory.Other);

    BuffDataAsset CreateCoverBuff(string name) => CreateBuff(name, BuffCategory.Cover);

    BuffDataAsset CreateBuff(string name, BuffCategory category)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 7;
        asset.Frame = EffectFrame.Silver;
        asset.Category = category;
        _created.Add(asset);
        return asset;
    }

    void CreateContext(int allyCount, int userIndex)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            playerAsset.Name = $"Player{i}";
            playerAsset.Speed = 10f;
            playerAsset.HP = 100;
            EnsureId(playerAsset);
            _created.Add(playerAsset);
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, _turnOrderCalculator);
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        _specialParameterManager = new SpecialParameterManager();

        _characters = battleMemberManager.Characters;
        foreach (var character in _characters)
        {
            character.SetCurrentHp(100);
        }
        var allies = _characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        _user = allies[userIndex];
        _others = allies.Where(a => a != _user).ToList();
        _enemy = _characters.Single(c => c.Team == CharacterTeam.Enemy);
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
