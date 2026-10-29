using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AbilityExecutor.Execute の行動負荷(ActionLoad)による使用者のゲージの戻しを検証する(ticket-327)。
// 根拠: Spec-Documents システム/ターン進行.md(軽いアビリティを使うと使用者のゲージが25戻る。通常は何も起きない)・
//   設計判断/ターン進行.md D-203(戻すのはExecuteの中、すり替わり先の決定後。戻し量はTurnOrderCalculator.GaugeRefundが区分から引く。Advance/Simulate/Delayは変えない)
public class AbilityExecutor_ActionLoad_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _user;
    CharacterStatus _ally;
    List<CharacterStatus> _enemies;
    IReadOnlyList<CharacterStatus> _characters;
    BuffDataAsset _nureba;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _abilityMotionState = new AbilityMotionState();
        CreateContext(allyCount: 1, enemyCount: 2);
        _nureba = CreateBuff("濡烏の加護");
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

    // ---- 使用者のゲージへの加算 ----

    // 軽いアビリティを使うと、使用者のゲージが25増える
    [Test]
    public void Execute_Lightなら使用者のゲージが25増える()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        _user.NextTurnCount = 10f;

        Execute(ability);

        Assert.AreEqual(35f, _user.NextTurnCount, 0.001f);
    }

    // 通常のアビリティを使っても、使用者のゲージは変わらない
    [Test]
    public void Execute_Normalなら使用者のゲージは変わらない()
    {
        var ability = CreateAbility("斬撃", ActionLoad.Normal);
        _user.NextTurnCount = 10f;

        Execute(ability);

        Assert.AreEqual(10f, _user.NextTurnCount, 0.001f);
    }

    // ActionLoadを設定していないアビリティ(既存のアセット相当)を使っても、使用者のゲージは変わらない
    [Test]
    public void Execute_ActionLoad未設定のアビリティではゲージは変わらない()
    {
        var ability = CreateAbility("斬撃");
        _user.NextTurnCount = 10f;

        Execute(ability);

        Assert.AreEqual(10f, _user.NextTurnCount, 0.001f);
    }

    // 軽いアビリティを2回使うと、戻し量が2回ぶん(50)足される
    [Test]
    public void Execute_Lightを2回使うと2回ぶん足される()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        _user.NextTurnCount = 0f;

        Execute(ability);
        Execute(ability);

        Assert.AreEqual(50f, _user.NextTurnCount, 0.001f);
    }

    // 軽いアビリティと通常のアビリティを順に使うと、軽い1回ぶん(25)だけ足される
    [Test]
    public void Execute_LightとNormalを順に使うとLightの1回ぶんだけ足される()
    {
        var light = CreateAbility("かじる", ActionLoad.Light);
        var normal = CreateAbility("斬撃", ActionLoad.Normal);
        _user.NextTurnCount = 0f;

        Execute(light);
        Execute(normal);

        Assert.AreEqual(25f, _user.NextTurnCount, 0.001f);
    }

    // 使用者のゲージが負(閾値を下回っている状態)でも、25を足すだけでクランプしない
    [Test]
    public void Execute_使用者のゲージが負でもLightは25足すだけ()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        _user.NextTurnCount = -50f;

        Execute(ability);

        Assert.AreEqual(-25f, _user.NextTurnCount, 0.001f);
    }

    // 使用者のゲージが閾値付近の正の値でも、25を足すだけで上限(100)でクランプしない
    [Test]
    public void Execute_使用者のゲージが正でもLightは25足すだけ()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        _user.NextTurnCount = 90f;

        Execute(ability);

        Assert.AreEqual(115f, _user.NextTurnCount, 0.001f);
    }

    // ---- 使用者以外には影響しない ----

    // 軽いアビリティを使っても、対象にした敵のゲージは変わらない
    [Test]
    public void Execute_Lightでも対象の敵のゲージは変わらない()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        _enemies[0].NextTurnCount = 30f;

        Execute(ability, _enemies[0]);

        Assert.AreEqual(30f, _enemies[0].NextTurnCount, 0.001f);
    }

    // 軽いアビリティを使っても、味方のゲージは変わらない
    [Test]
    public void Execute_Lightでも味方のゲージは変わらない()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        _ally.NextTurnCount = 30f;

        Execute(ability, _enemies[0]);

        Assert.AreEqual(30f, _ally.NextTurnCount, 0.001f);
    }

    // 軽いアビリティを使っても、対象にしていない敵のゲージは変わらない
    [Test]
    public void Execute_Lightでも対象にしていない敵のゲージは変わらない()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        _enemies[1].NextTurnCount = 30f;

        Execute(ability, _enemies[0]);

        Assert.AreEqual(30f, _enemies[1].NextTurnCount, 0.001f);
    }

    // 全体攻撃の軽いアビリティでも、敵全員のゲージは変わらず使用者だけが25増える
    [Test]
    public void Execute_全体攻撃のLightでも使用者だけが25増える()
    {
        var ability = CreateAbility("かじる", ActionLoad.Light);
        ability.Target = AbilityTarget.All;
        _user.NextTurnCount = 0f;
        foreach (var enemy in _enemies)
        {
            enemy.NextTurnCount = 30f;
        }

        Execute(ability);

        Assert.AreEqual(25f, _user.NextTurnCount, 0.001f);
        Assert.AreEqual(30f, _enemies[0].NextTurnCount, 0.001f);
        Assert.AreEqual(30f, _enemies[1].NextTurnCount, 0.001f);
    }

    // ---- すり替わり先の負荷が使われる ----

    // 通常のアビリティが軽いアビリティにすり替わったとき、すり替わり先の負荷(Light)で25戻る
    [Test]
    public void Execute_NormalからLightにすり替わるとLightの25が足される()
    {
        var variant = CreateAbility("憑依斬(濡鳥)", ActionLoad.Light);
        var outer = CreateVariantAbility("憑依斬", ActionLoad.Normal, (_nureba, variant));
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);
        _user.NextTurnCount = 0f;

        Execute(outer);

        Assert.AreEqual(25f, _user.NextTurnCount, 0.001f);
    }

    // 軽いアビリティが通常のアビリティにすり替わったとき、すり替わり先の負荷(Normal)で何も戻らない(すり替わる前のLightは使われない)
    [Test]
    public void Execute_LightからNormalにすり替わると戻らない()
    {
        var variant = CreateAbility("憑依斬(濡鳥)", ActionLoad.Normal);
        var outer = CreateVariantAbility("憑依斬", ActionLoad.Light, (_nureba, variant));
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);
        _user.NextTurnCount = 0f;

        Execute(outer);

        Assert.AreEqual(0f, _user.NextTurnCount, 0.001f);
    }

    // 当てはまる加護が無くすり替わらないときは、すり替わる前のアビリティの負荷(Light)で25戻る
    [Test]
    public void Execute_すり替わらないときは元のアビリティの負荷が使われる()
    {
        var variant = CreateAbility("憑依斬(濡鳥)", ActionLoad.Normal);
        var outer = CreateVariantAbility("憑依斬", ActionLoad.Light, (_nureba, variant));
        _user.NextTurnCount = 0f;

        Execute(outer);

        Assert.AreEqual(25f, _user.NextTurnCount, 0.001f);
    }

    // ---- 戻した後の行動順 ----

    // 行動直後(ゲージ0)の使用者が軽いアビリティを使うと、次の手番が通常より早く来る。
    // 使用者(速度10・あと10tick)と敵(速度10・ゲージ20=あと8tick)で、通常なら敵が先、軽いアビリティなら使用者(あと7.5tick)が先になる
    [Test]
    public void Execute_Lightを使うと次の手番が通常より早く来て順番が入れ替わる()
    {
        var enemy = _enemies[0];
        var pair = new List<CharacterStatus> { _user, enemy };

        _user.NextTurnCount = 0f;
        enemy.NextTurnCount = 20f;
        Execute(CreateAbility("斬撃", ActionLoad.Normal), enemy);
        var afterNormal = _turnOrderCalculator.Simulate(pair, 1)[0].Actor;

        _user.NextTurnCount = 0f;
        enemy.NextTurnCount = 20f;
        Execute(CreateAbility("かじる", ActionLoad.Light), enemy);
        var afterLight = _turnOrderCalculator.Simulate(pair, 1)[0].Actor;

        Assert.AreEqual(enemy, afterNormal);
        Assert.AreEqual(_user, afterLight);
    }

    // ---- helpers ----

    void Execute(AbilityDataAsset ability, CharacterStatus selectedTarget = null)
    {
        AbilityExecutor.Execute(
            ability, _user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState,
            selectedTarget ?? _enemies[0]);
    }

    AbilityDataAsset CreateAbility(string name, ActionLoad? load = null)
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        InitAbility(asset, name, load);
        return asset;
    }

    void InitAbility(AbilityDataAsset asset, string name, ActionLoad? load)
    {
        asset.Name = name;
        asset.Power = 1f;
        asset.AttackCount = 1;
        asset.Target = AbilityTarget.Single;
        asset.MotionStateName = name;
        if (load.HasValue)
        {
            asset.ActionLoad = load.Value;
        }
        _created.Add(asset);
    }

    BuffVariantAbilityDataAsset CreateVariantAbility(string name, ActionLoad load, params (BuffDataAsset requiredBuff, AbilityDataAsset ability)[] variants)
    {
        var ability = ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
        InitAbility(ability, name, load);
        ability.Variants = variants
            .Select(v => new BuffVariantAbilityDataAsset.Variant { RequiredBuff = v.requiredBuff, Ability = v.ability })
            .ToList();
        return ability;
    }

    BuffDataAsset CreateBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        EnsureOnValidate(asset, typeof(StatusEffectDataAsset));
        _created.Add(asset);
        return asset;
    }

    // OnValidateはCreateInstanceでは自動実行されずIdが空のままになるため、明示的に呼ぶ
    static void EnsureOnValidate(ScriptableObject asset, System.Type declaringType)
    {
        var onValidate = declaringType.GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    void CreateContext(int allyCount, int enemyCount)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < 1 + allyCount; i++)
        {
            var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            playerAsset.Name = $"Player{i}";
            playerAsset.Speed = 10f;
            playerAsset.HP = 100;
            EnsureOnValidate(playerAsset, typeof(CharacterDataAsset));
            _created.Add(playerAsset);
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            enemyAsset.Speed = 10f;
            enemyAsset.HP = 100;
            EnsureOnValidate(enemyAsset, typeof(CharacterDataAsset));
            _created.Add(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, _turnOrderCalculator);
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        _specialParameterManager = new SpecialParameterManager();

        _characters = battleMemberManager.Characters;
        var players = _characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        _user = players[0];
        _ally = players[1];
        _enemies = _characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        foreach (var c in _characters)
        {
            c.SetCurrentHp(100);
        }
    }
}
