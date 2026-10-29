using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;

// 回復アビリティ(AbilityDataAsset.EffectType == Heal)を AbilityExecutor.Execute で実行したときの検証。
// 根拠: チケット#317 実装方針「期待される挙動 > AbilityExecutor.Execute(EffectType=Heal, Target=AllAlly)」
//       回復量 = round(Power + 使用者のAttack)。防御・属性耐性・攻撃属性耐性は無視。HPへの反映は NotifyHit まで遅延する。
// 実装方針から決めきれず、こう仮定した点:
// - 列挙型は AbilityEffectType { Damage, Heal }、フィールドは AbilityDataAsset.EffectType(public)
// - 小数の丸めは (int)Math.Round(...) で、0.4 → 切り捨て、0.6 → 切り上げ(.5 ちょうどの丸め方向は検証しない)
public class AbilityExecutor_Heal_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _user;          // 回復を使う味方(並びの真ん中に置く)
    List<CharacterStatus> _others;  // 使った本人以外の味方
    CharacterStatus _enemy;
    IReadOnlyList<CharacterStatus> _characters;
    AbilityMotionRequest? _received;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _received = null;
        CreateContext(allyCount: 3, userIndex: 1, userAttack: 60f);
        _abilityMotionState = new AbilityMotionState();
        _abilityMotionState.OnMotionRequested.Subscribe(r => _received = r);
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

    // ---- 対象 ----

    // 生きている味方3人なら、1ヒットの内訳に3人ぶん入る
    [Test]
    public void Execute_Heal_生きている味方全員がヒットの内訳に入る()
    {
        Execute(CreateHeal(power: 0f, attackCount: 1));

        Assert.AreEqual(1, _received.Value.Hits.Count);
        Assert.AreEqual(3, _received.Value.Hits[0].TargetDamages.Count);
    }

    // 内訳の全員が IsHeal = true
    [Test]
    public void Execute_Heal_内訳はすべてIsHealがtrue()
    {
        Execute(CreateHeal(power: 0f, attackCount: 1));

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => t.IsHeal));
    }

    // 使用者本人も対象に含まれる
    [Test]
    public void Execute_Heal_使用者本人も含まれる()
    {
        Execute(CreateHeal(power: 0f, attackCount: 1));

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.Any(t => t.Target == _user));
    }

    // 戦闘不能(HP0)の味方は内訳に入らない
    [Test]
    public void Execute_Heal_戦闘不能の味方は含まれない()
    {
        _others[0].SetCurrentHp(0);

        Execute(CreateHeal(power: 0f, attackCount: 1));

        var targets = _received.Value.Hits[0].TargetDamages.Select(t => t.Target).ToList();
        Assert.IsFalse(targets.Contains(_others[0]));
        Assert.AreEqual(2, targets.Count);
    }

    // 敵チームは内訳に入らない
    [Test]
    public void Execute_Heal_敵は含まれない()
    {
        Execute(CreateHeal(power: 0f, attackCount: 1));

        Assert.IsFalse(_received.Value.Hits[0].TargetDamages.Any(t => t.Target == _enemy));
    }

    // ---- 回復量 ----

    // Power=0・使用者Attack=60 なら全員60
    [Test]
    public void Execute_Heal_Power0でAttack60なら全員60()
    {
        Execute(CreateHeal(power: 0f, attackCount: 1));

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => t.Damage == 60));
    }

    // Power=10・使用者Attack=60 なら全員70(Power が加算される)
    [Test]
    public void Execute_Heal_Power10でAttack60なら全員70()
    {
        Execute(CreateHeal(power: 10f, attackCount: 1));

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => t.Damage == 70));
    }

    // 対象の防御・属性耐性・攻撃属性耐性の値は回復量に影響しない
    [Test]
    public void Execute_Heal_対象の防御と耐性は回復量に影響しない()
    {
        foreach (var other in _others)
        {
            other.Defense = 999f;
            other.AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 1f });
            other.AttackTypeResistance.Add(new AttackTypeResistanceEntry { Type = AttackType.Melee, Value = 1f });
        }
        var ability = CreateHeal(power: 0f, attackCount: 1);
        ability.Attribute = AttributeType.Fire;
        ability.AttackType = AttackType.Melee;

        Execute(ability);

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => t.Damage == 60));
    }

    // 小数の Power + Attack は四捨五入される(60.4 → 60、60.6 → 61)
    [TestCase(0.4f, 60)]
    [TestCase(0.6f, 61)]
    public void Execute_Heal_回復量は四捨五入される(float power, int expected)
    {
        Execute(CreateHeal(power: power, attackCount: 1));

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => t.Damage == expected));
    }

    // 使用者の Attack が 0 で Power も 0 なら回復量は 0
    [Test]
    public void Execute_Heal_合計が0なら回復量は0()
    {
        _user.Attack = 0f;

        Execute(CreateHeal(power: 0f, attackCount: 1));

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => t.Damage == 0));
    }

    // 合計が負になる場合(Attack がマイナス)でも回復量は 0 に抑えられ、負にならない
    [Test]
    public void Execute_Heal_合計が負でも回復量は0()
    {
        _user.Attack = -100f;

        Execute(CreateHeal(power: 10f, attackCount: 1));

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => t.Damage == 0));
    }

    // ---- HP反映の遅延 ----

    // Execute の時点では誰のHPも増えない
    [Test]
    public void Execute_Heal_Execute時点ではHPが増えない()
    {
        SetAlliesHp(50);

        Execute(CreateHeal(power: 0f, attackCount: 1));

        Assert.IsTrue(Allies().All(c => c.CurrentHp.CurrentValue == 50));
    }

    // NotifyHit を呼ぶと味方全員のHPが回復量ぶん増える
    [Test]
    public void Execute_Heal_NotifyHitで味方全員のHPが増える()
    {
        SetAlliesHp(10);

        Execute(CreateHeal(power: 0f, attackCount: 1));
        _abilityMotionState.NotifyHit();

        Assert.IsTrue(Allies().All(c => c.CurrentHp.CurrentValue == 70));
    }

    // 敵のHPは回復で変化しない
    [Test]
    public void Execute_Heal_NotifyHitで敵のHPは変化しない()
    {
        _enemy.SetCurrentHp(10);

        Execute(CreateHeal(power: 0f, attackCount: 1));
        _abilityMotionState.NotifyHit();

        Assert.AreEqual(10, _enemy.CurrentHp.CurrentValue);
    }

    // ---- AttackCount ----

    // AttackCount=0 のときヒットは作られず、NotifyHit を呼んでも誰も回復しない
    [Test]
    public void Execute_Heal_AttackCount0ならヒットが作られず誰も回復しない()
    {
        SetAlliesHp(10);

        Execute(CreateHeal(power: 0f, attackCount: 0));

        Assert.AreEqual(0, _received.Value.Hits.Count);
        LogAssert.Expect(LogType.Warning, new Regex("NotifyHit"));
        _abilityMotionState.NotifyHit();
        Assert.IsTrue(Allies().All(c => c.CurrentHp.CurrentValue == 10));
    }

    // ---- 既定値・既存挙動 ----

    // EffectType の既定は Damage(既存アビリティの挙動が変わらない)
    [Test]
    public void EffectType_既定はDamage()
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        _created.Add(ability);

        Assert.AreEqual(AbilityEffectType.Damage, ability.EffectType);
    }

    // EffectType が Damage のアビリティは従来どおり IsHeal = false でダメージになる
    [Test]
    public void Execute_Damage_内訳はIsHealがfalse()
    {
        var ability = CreateHeal(power: 10f, attackCount: 1);
        ability.EffectType = AbilityEffectType.Damage;
        ability.Target = AbilityTarget.Single;

        Execute(ability);

        Assert.IsTrue(_received.Value.Hits[0].TargetDamages.All(t => !t.IsHeal));
    }

    // ---- helpers ----

    void Execute(AbilityDataAsset ability) =>
        AbilityExecutor.Execute(ability, _user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, _enemy);

    IEnumerable<CharacterStatus> Allies() => _characters.Where(c => c.Team == CharacterTeam.Player);

    void SetAlliesHp(int hp)
    {
        foreach (var c in Allies())
        {
            c.SetCurrentHp(hp);
        }
    }

    AbilityDataAsset CreateHeal(float power, int attackCount)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Name = "癒しの風";
        asset.Power = power;
        asset.AttackCount = attackCount;
        asset.Target = AbilityTarget.AllAlly;
        asset.EffectType = AbilityEffectType.Heal;
        _created.Add(asset);
        return asset;
    }

    void CreateContext(int allyCount, int userIndex, float userAttack)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            playerAsset.Name = $"Player{i}";
            playerAsset.Speed = 10f;
            playerAsset.HP = 100;
            playerAsset.Attack = i == userIndex ? userAttack : 10f;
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
