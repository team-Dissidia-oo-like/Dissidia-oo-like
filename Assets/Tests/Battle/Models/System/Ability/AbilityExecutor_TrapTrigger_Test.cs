using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 絶対の大魔導士(TrapTriggerBuffDataAsset)を持つ使用者がトラップの付いた敵を攻撃したとき、
// AbilityExecutor.Execute がトラップの誘発の予約(IReadOnlyList<TrapTrigger>)を戻り値で返すことの検証。
// 根拠: チケット#324の実装方針「追加・変更するもの 3.」「期待される挙動(テストの観点) - AbilityExecutor.Execute の戻り値(予約)」
// 実装方針に無い前提(シグネチャの細部):
// - TrapTrigger は readonly struct で、Bearer(CharacterStatus)と Trap(ActiveStatusEffect)のプロパティを持つ
// - TrapTriggerBuffDataAsset は BuffDataAsset の派生で、StatusEffectManager.TryApply で使用者に付けることで「持っている」状態にする
// - 使用者への TriggeredBuffs の付き先は既定(使用者本人)
// - 全体攻撃の予約は「対象ごとにまとまって並ぶ」ことだけを検証し、対象間の順序は問わない
public class AbilityExecutor_TrapTrigger_Test
{
    const float AbilityPower = 10f;

    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _user;    // 攻撃する使用者(プレイヤー)
    CharacterStatus _ally;    // 使用者の味方
    CharacterStatus _setter;  // 敵にトラップを付けたキャラ(トラップの付与者 Source)
    List<CharacterStatus> _enemies;
    IReadOnlyList<CharacterStatus> _characters;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _abilityMotionState = new AbilityMotionState();
        CreateContext();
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

    // フィクスチャが実際のゲームと同じ前提(使用者・対象・トラップの付与者が実在し生存している)であることの確認
    [Test]
    public void フィクスチャ_使用者と対象と付与者が実在し生存している()
    {
        Assert.IsNotNull(_user);
        Assert.IsNotNull(_setter);
        Assert.AreEqual(3, _enemies.Count);
        Assert.IsTrue(_characters.All(c => c.IsAlive), "全員HP100で生存しているはず");
        Assert.IsFalse(string.IsNullOrEmpty(_user.Id));
        Assert.IsFalse(string.IsNullOrEmpty(_setter.Id));
    }

    // ---- 予約が取れる基本ケース ----

    // 使用者が絶対の大魔導士を持ち、対象にトラップが1つ付いていれば、予約は1件で Bearer は対象
    [Test]
    public void Execute_対象にトラップが1つなら予約が1件でBearerは対象()
    {
        GiveTrapTriggerBuff(_user);
        var trap = ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");

        var triggers = Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        Assert.AreEqual(1, triggers.Count);
        Assert.AreSame(_enemies[0], triggers[0].Bearer);
        Assert.AreSame(trap, triggers[0].Trap.Asset);
    }

    // 対象に2種類のトラップが付いていれば予約は2件で、並びは AppliedOrder 順(付いた順)
    [Test]
    public void Execute_対象に2種類のトラップなら予約は付いた順に2件()
    {
        GiveTrapTriggerBuff(_user);
        var first = ApplyTrap(_enemies[0], "（トラップ）コメット", TrapScope.AllOfTeam);
        var second = ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");

        var triggers = Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        CollectionAssert.AreEqual(new StatusEffectDataAsset[] { first, second }, triggers.Select(t => t.Trap.Asset).ToArray());
        Assert.IsTrue(triggers.All(t => t.Bearer == _enemies[0]));
    }

    // 全体攻撃で、トラップ付きの敵が2体・付いていない敵が1体なら、予約は付いている敵ぶんだけで、トラップの無い敵は含まれない
    [Test]
    public void Execute_全体攻撃ではトラップの付いた敵ごとに予約が並びトラップの無い敵は含まれない()
    {
        GiveTrapTriggerBuff(_user);
        var comet = ApplyTrap(_enemies[0], "（トラップ）コメット", TrapScope.AllOfTeam);
        var claymore = ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");
        var comet1 = ApplyTrap(_enemies[1], "（トラップ）コメット(1)", TrapScope.AllOfTeam);

        var triggers = Execute(CreateAbility(AbilityTarget.All), _user, _enemies[0]);

        Assert.AreEqual(3, triggers.Count);
        Assert.IsFalse(triggers.Any(t => t.Bearer == _enemies[2]), "トラップの無い敵は予約に含まれないはず");
        CollectionAssert.AreEqual(new StatusEffectDataAsset[] { comet, claymore }, triggers.Where(t => t.Bearer == _enemies[0]).Select(t => t.Trap.Asset).ToArray());
        CollectionAssert.AreEqual(new StatusEffectDataAsset[] { comet1 }, triggers.Where(t => t.Bearer == _enemies[1]).Select(t => t.Trap.Asset).ToArray());
        Assert.IsTrue(IsGroupedByBearer(triggers), "予約は対象ごとにまとまって並ぶはず");
    }

    // 多段ヒット(攻撃回数3)でも、予約は対象×トラップごとに1件でヒット数ぶんには増えない
    [Test]
    public void Execute_多段ヒットでも予約はヒット数ぶんに増えない()
    {
        GiveTrapTriggerBuff(_user);
        ApplyTrap(_enemies[0], "（トラップ）コメット", TrapScope.AllOfTeam);
        ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");

        var triggers = Execute(CreateAbility(AbilityTarget.Single, attackCount: 3), _user, _enemies[0]);

        Assert.AreEqual(2, triggers.Count);
    }

    // ---- 予約が空になるケース ----

    // 使用者が絶対の大魔導士を持っていなければ、トラップが付いていても予約は空
    [Test]
    public void Execute_使用者がバフを持っていなければ空()
    {
        ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");

        var triggers = Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        Assert.AreEqual(0, triggers.Count);
    }

    // 使用者が持つのが同名の素の BuffDataAsset(TrapTriggerBuffDataAsset でない)なら、名前が同じでも予約は空(名前では判定しない)
    [Test]
    public void Execute_同名でも素のバフなら空()
    {
        var plain = ScriptableObject.CreateInstance<BuffDataAsset>();
        plain.Name = "絶対の大魔導士";
        plain.DurationTurns = 5;
        plain.Frame = EffectFrame.Gold;
        _created.Add(plain);
        _statusEffectManager.TryApply(_user.Id, plain, _user);
        ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");

        var triggers = Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        Assert.AreEqual(0, triggers.Count);
    }

    // 対象にトラップが付いていなければ、使用者がバフを持っていても予約は空
    [Test]
    public void Execute_対象にトラップが無ければ空()
    {
        GiveTrapTriggerBuff(_user);

        var triggers = Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        Assert.AreEqual(0, triggers.Count);
    }

    // トラップ以外のデバフしか付いていない対象は、予約に入らない
    [Test]
    public void Execute_トラップ以外のデバフだけなら空()
    {
        GiveTrapTriggerBuff(_user);
        var debuff = ScriptableObject.CreateInstance<DebuffDataAsset>();
        debuff.Name = "攻撃力ダウン";
        debuff.DurationTurns = 3;
        debuff.Frame = EffectFrame.None;
        _created.Add(debuff);
        _statusEffectManager.TryApply(_enemies[0].Id, debuff, _setter);

        var triggers = Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        Assert.AreEqual(0, triggers.Count);
    }

    // 味方対象のアビリティ(SingleAlly・AllAlly)は、味方にトラップが付いていても予約は空
    [TestCase(AbilityTarget.SingleAlly)]
    [TestCase(AbilityTarget.AllAlly)]
    public void Execute_味方対象のアビリティなら空(AbilityTarget target)
    {
        GiveTrapTriggerBuff(_user);
        ApplyTrap(_ally, "（トラップ）サンダークレイモア");

        var triggers = Execute(CreateAbility(target), _user, _ally);

        Assert.AreEqual(0, triggers.Count);
    }

    // 攻撃回数が0のアビリティは、トラップが付いていても予約は空
    [Test]
    public void Execute_攻撃回数0なら空()
    {
        GiveTrapTriggerBuff(_user);
        ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");

        var triggers = Execute(CreateAbility(AbilityTarget.Single, attackCount: 0), _user, _enemies[0]);

        Assert.AreEqual(0, triggers.Count);
    }

    // ---- 付与前に予約を取る ----

    // この Execute 自体が絶対の大魔導士を付ける(EX-メテオ初回)なら、付与前に予約を取るので空
    [Test]
    public void Execute_この攻撃で絶対の大魔導士を付けるなら空()
    {
        ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");
        var ability = CreateAbility(AbilityTarget.Single);
        ability.TriggeredBuffs = new BuffDataAsset[] { CreateTrapTriggerBuff() };

        var triggers = Execute(ability, _user, _enemies[0]);

        Assert.AreEqual(0, triggers.Count);
        Assert.IsTrue(HasTrapTriggerBuff(_user), "前提: 攻撃の結果、使用者にバフが付いている");
    }

    // この Execute 自体がトラップを付ける場合、使用者が既にバフ持ちでも、新しく付けたトラップは予約に入らず、すでに付いていたトラップだけが入る
    [Test]
    public void Execute_この攻撃で付けた新しいトラップは予約に入らない()
    {
        GiveTrapTriggerBuff(_user);
        var existing = ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");
        var ability = CreateAbility(AbilityTarget.Single);
        var added = CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam);
        ability.TriggeredDebuffs = new DebuffDataAsset[] { added };

        var triggers = Execute(ability, _user, _enemies[0]);

        Assert.AreEqual(1, triggers.Count);
        Assert.AreSame(existing, triggers[0].Trap.Asset);
        Assert.IsTrue(_statusEffectManager.GetActiveEffects(_enemies[0].Id).Any(e => e.Asset == added), "前提: 新しいトラップは付いている");
    }

    // 同名トラップを再付与する攻撃では、予約は付与前の旧トラップ(ActiveStatusEffect)を指し、付与後に入れ替わっても発動の要求を作れる
    [Test]
    public void Execute_同名トラップの再付与でも予約は付与前の旧トラップを指す()
    {
        GiveTrapTriggerBuff(_user);
        var trap = ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");
        var old = _statusEffectManager.GetActiveEffects(_enemies[0].Id).Single();
        var ability = CreateAbility(AbilityTarget.Single);
        ability.TriggeredDebuffs = new DebuffDataAsset[] { trap };

        var triggers = Execute(ability, _user, _enemies[0]);

        var current = _statusEffectManager.GetActiveEffects(_enemies[0].Id).Single();
        Assert.AreNotSame(old, current, "前提: 再付与でトラップのActiveStatusEffectが入れ替わっている");
        Assert.AreEqual(1, triggers.Count);
        Assert.AreSame(old, triggers[0].Trap);
        Assert.IsTrue(TrapExecutor.CreateTriggeredRequest(triggers[0], _characters).HasValue, "入れ替わった後でも旧トラップで要求を作れるはず");
    }

    // ---- かばう ----

    // 敵の騎士にかばわれた攻撃では、予約はすり替え後の対象(かばうキャラ)のトラップだけで、狙われた敵のトラップは入らない
    [Test]
    public void Execute_かばわれた攻撃では予約はかばうキャラのトラップ()
    {
        GiveTrapTriggerBuff(_user);
        var coveredTrap = ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア");
        var covererTrap = ApplyTrap(_enemies[1], "（トラップ）コメット", TrapScope.AllOfTeam);
        var coverBuff = ScriptableObject.CreateInstance<BuffDataAsset>();
        coverBuff.Name = "かばう";
        coverBuff.DurationTurns = 7;
        coverBuff.Frame = EffectFrame.Silver;
        coverBuff.Category = BuffCategory.Cover;
        _created.Add(coverBuff);
        _statusEffectManager.TryApply(_enemies[0].Id, coverBuff, _enemies[1]);

        var triggers = Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        Assert.AreEqual(1, triggers.Count);
        Assert.AreSame(_enemies[1], triggers[0].Bearer);
        Assert.AreSame(covererTrap, triggers[0].Trap.Asset);
        Assert.AreNotSame(coveredTrap, triggers[0].Trap.Asset);
    }

    // ---- 解除しない ----

    // Execute の後も、対象のトラップは StatusEffectManager に残っている(RemainingTurns も変わらない)
    [Test]
    public void Execute_予約を取った後も対象のトラップは残る()
    {
        GiveTrapTriggerBuff(_user);
        ApplyTrap(_enemies[0], "（トラップ）サンダークレイモア", duration: 3);

        Execute(CreateAbility(AbilityTarget.Single), _user, _enemies[0]);

        var remaining = _statusEffectManager.GetActiveEffects(_enemies[0].Id).Where(e => e.Asset is TrapDebuffDataAsset).ToList();
        Assert.AreEqual(1, remaining.Count);
        Assert.AreEqual(3, remaining[0].RemainingTurns);
    }

    // ---- helpers ----

    IReadOnlyList<TrapTrigger> Execute(AbilityDataAsset ability, CharacterStatus user, CharacterStatus selectedTarget) =>
        AbilityExecutor.Execute(ability, user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, selectedTarget).TrapTriggers;

    static bool IsGroupedByBearer(IReadOnlyList<TrapTrigger> triggers)
    {
        var seen = new HashSet<CharacterStatus>();
        CharacterStatus previous = null;
        foreach (var trigger in triggers)
        {
            if (trigger.Bearer != previous && !seen.Add(trigger.Bearer))
            {
                return false;
            }
            previous = trigger.Bearer;
        }
        return true;
    }

    void GiveTrapTriggerBuff(CharacterStatus character) =>
        _statusEffectManager.TryApply(character.Id, CreateTrapTriggerBuff(), character);

    bool HasTrapTriggerBuff(CharacterStatus character) =>
        _statusEffectManager.GetActiveEffects(character.Id).Any(e => e.Asset is TrapTriggerBuffDataAsset);

    TrapTriggerBuffDataAsset CreateTrapTriggerBuff()
    {
        var asset = ScriptableObject.CreateInstance<TrapTriggerBuffDataAsset>();
        asset.Name = "絶対の大魔導士";
        asset.DurationTurns = 5;
        asset.Frame = EffectFrame.Gold;
        _created.Add(asset);
        return asset;
    }

    // 付与者(Source)は実在し生存している _setter
    TrapDebuffDataAsset ApplyTrap(CharacterStatus bearer, string name, TrapScope scope = TrapScope.Self, int duration = 3)
    {
        var trap = CreateTrap(name, scope, duration);
        Assert.IsTrue(_statusEffectManager.TryApply(bearer.Id, trap, _setter), "前提: トラップが付いている");
        return trap;
    }

    TrapDebuffDataAsset CreateTrap(string name, TrapScope scope, int duration = 3)
    {
        var baseAbility = ScriptableObject.CreateInstance<AbilityDataAsset>();
        baseAbility.Name = name + "の元のアビリティ";
        baseAbility.Power = 10f;
        baseAbility.AttackCount = 1;
        baseAbility.Target = scope == TrapScope.Self ? AbilityTarget.Single : AbilityTarget.All;
        _created.Add(baseAbility);

        var trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
        trap.Name = name;
        trap.DurationTurns = duration;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.Scope = scope;
        _created.Add(trap);
        return trap;
    }

    AbilityDataAsset CreateAbility(AbilityTarget target, int attackCount = 1)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Name = "攻撃";
        asset.Power = AbilityPower;
        asset.AttackCount = attackCount;
        asset.Target = target;
        _created.Add(asset);
        return asset;
    }

    // プレイヤー3人(使用者・味方・トラップの付与者)と敵3体を用意する。全員HP100・攻撃力0・防御力0
    void CreateContext()
    {
        var userAsset = CreatePlayerAsset("User");
        var allyAsset = CreatePlayerAsset("Ally");
        var setterAsset = CreatePlayerAsset("Setter");
        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < 3; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            EnsureId(enemyAsset);
            _created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(userAsset, 0),
                new PlayerDataPositionPair(allyAsset, 1),
                new PlayerDataPositionPair(setterAsset, 2),
            },
            enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, _turnOrderCalculator);
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        _specialParameterManager = new SpecialParameterManager();

        _characters = battleMemberManager.Characters;
        foreach (var character in _characters)
        {
            character.SetCurrentHp(100);
            character.Attack = 0f;
            character.Defense = 0f;
            character.AttributeResistance = new List<AttributeTypeResistanceEntry>();
            character.AttackTypeResistance = new List<AttackTypeResistanceEntry>();
        }
        _user = _characters.Single(c => c.Name == "User");
        _ally = _characters.Single(c => c.Name == "Ally");
        _setter = _characters.Single(c => c.Name == "Setter");
        _enemies = _characters.Where(c => c.Team == CharacterTeam.Enemy).OrderBy(c => c.Name).ToList();
    }

    PlayerDataAsset CreatePlayerAsset(string name)
    {
        var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        asset.Name = name;
        asset.Speed = 10f;
        asset.HP = 100;
        EnsureId(asset);
        _created.Add(asset);
        return asset;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
