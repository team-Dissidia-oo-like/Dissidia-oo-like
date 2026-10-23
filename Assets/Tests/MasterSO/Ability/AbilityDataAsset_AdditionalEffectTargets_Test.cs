using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 追加効果を持つ派生アセット(スティールショット・ミラージュスワップ・ホワイトレーザー)が、
// 対象全員のIDの一覧を受け取る1回の呼び出し(D-169)で、設計書どおりに効果を及ぼすことを検証する。
// 根拠: Spec-Documents システム/アビリティ実行.md「追加効果の発動タイミング」・登場クラス表・「気をつける点」、
//       システム/状態効果/README.md「ゲームとしての仕様」、設計判断/アビリティ実行.md D-169、設計判断/状態効果/README.md D-170
// 設計書に無い前提(シグネチャ):
//   AbilityDataAsset.ApplyAdditionalEffect(string userId, IReadOnlyList<string> targetIds,
//       StatusEffectManager statusEffectManager, TurnOrderCalculator turnOrderCalculator, IReadOnlyList<CharacterStatus> characters)
//   ミラージュスワップの「味方」は、charactersのうち使用者と同じチームのキャラ(使用者を含む)。並び順はcharactersの順。
public class AbilityDataAsset_AdditionalEffectTargets_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    List<CharacterStatus> _allies;
    List<CharacterStatus> _enemies;
    IReadOnlyList<CharacterStatus> _characters;
    CharacterStatus _user;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext(allyCount: 2, enemyCount: 2);
        _user = _allies[0];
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

    // ---- スティールショット(BuffStealAbilityDataAsset) ----

    // 生きている対象それぞれからバフを1つずつ奪い、使用者に付ける
    [Test]
    public void BuffSteal_生きている対象それぞれから1つずつ奪う()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _statusEffectManager.TryApply(_enemies[1].Id, CreateBuff("攻撃力アップ"));
        var ability = CreateAbility<BuffStealAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsTrue(HasEffect(_user, "加速"));
        Assert.IsTrue(HasEffect(_user, "攻撃力アップ"));
        Assert.AreEqual(0, _statusEffectManager.GetActiveEffects(_enemies[0].Id).Count);
        Assert.AreEqual(0, _statusEffectManager.GetActiveEffects(_enemies[1].Id).Count);
    }

    // 1人の対象から奪うのは1つだけ(バフを2つ持っていても1つは残る)
    [Test]
    public void BuffSteal_1人の対象から奪うのは1つだけ()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("攻撃力アップ"));
        var ability = CreateAbility<BuffStealAbilityDataAsset>();

        Apply(ability, _enemies[0]);

        Assert.AreEqual(1, _statusEffectManager.GetActiveEffects(_enemies[0].Id).Count);
        Assert.AreEqual(1, _statusEffectManager.GetActiveEffects(_user.Id).Count);
    }

    // 発動の瞬間に戦闘不能の対象からは奪わない(バフはその対象に残る)
    [Test]
    public void BuffSteal_戦闘不能の対象からは奪わない()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _enemies[0].SetCurrentHp(0);
        var ability = CreateAbility<BuffStealAbilityDataAsset>();

        Apply(ability, _enemies[0]);

        Assert.IsTrue(HasEffect(_enemies[0], "加速"));
        Assert.IsFalse(HasEffect(_user, "加速"));
    }

    // 対象の一部だけが戦闘不能なら、生きている対象からだけ奪う
    [Test]
    public void BuffSteal_生きている対象からだけ奪う()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _statusEffectManager.TryApply(_enemies[1].Id, CreateBuff("攻撃力アップ"));
        _enemies[0].SetCurrentHp(0);
        var ability = CreateAbility<BuffStealAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsTrue(HasEffect(_enemies[0], "加速"));
        Assert.IsTrue(HasEffect(_user, "攻撃力アップ"));
        Assert.IsFalse(HasEffect(_user, "加速"));
    }

    // 奪ったバフは元の残りターンのまま付く(D-171)
    [Test]
    public void BuffSteal_奪ったバフは元の残りターンのまま付く()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速", duration: 3));
        _statusEffectManager.GetActiveEffects(_enemies[0].Id).Single().RemainingTurns = 1;
        var ability = CreateAbility<BuffStealAbilityDataAsset>();

        Apply(ability, _enemies[0]);

        Assert.AreEqual(1, _statusEffectManager.GetActiveEffects(_user.Id).Single(e => e.Name == "加速").RemainingTurns);
    }

    // ---- ミラージュスワップ(StatusSwapAbilityDataAsset) ----

    // 敵全体のバフが味方全体へ移る(使用者1人と狙った敵1体の間ではない)
    [Test]
    public void StatusSwap_敵全体のバフが味方全体へ移る()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _statusEffectManager.TryApply(_enemies[1].Id, CreateBuff("攻撃力アップ"));
        var ability = CreateAbility<StatusSwapAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsFalse(_enemies.Any(e => _statusEffectManager.GetActiveEffects(e.Id).Any(x => x.Asset is BuffDataAsset)));
        Assert.AreEqual(2, _allies.Sum(a => _statusEffectManager.GetActiveEffects(a.Id).Count(x => x.Asset is BuffDataAsset)));
    }

    // 使用者以外の味方のデバフも、敵側へ移る
    [Test]
    public void StatusSwap_使用者以外の味方のデバフも敵へ移る()
    {
        _statusEffectManager.TryApply(_allies[1].Id, CreateDebuff("攻撃力ダウン"));
        var ability = CreateAbility<StatusSwapAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsFalse(HasEffect(_allies[1], "攻撃力ダウン"));
        Assert.IsTrue(_enemies.Any(e => HasEffect(e, "攻撃力ダウン")));
    }

    // 使用者以外の味方も、敵のバフの受け取り手になる(効果の少ない味方が受け取る)
    [Test]
    public void StatusSwap_使用者以外の味方もバフを受け取る()
    {
        _statusEffectManager.TryApply(_user.Id, CreateBuff("使用者のバフ"));
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var ability = CreateAbility<StatusSwapAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsTrue(HasEffect(_allies[1], "加速"));
    }

    // 戦闘不能の敵のバフは移らない
    [Test]
    public void StatusSwap_戦闘不能の敵のバフは移らない()
    {
        _statusEffectManager.TryApply(_enemies[1].Id, CreateBuff("加速"));
        _enemies[1].SetCurrentHp(0);
        var ability = CreateAbility<StatusSwapAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsTrue(HasEffect(_enemies[1], "加速"));
        Assert.IsFalse(_allies.Any(a => HasEffect(a, "加速")));
    }

    // 戦闘不能の味方はデバフを手放さず、バフも受け取らない
    [Test]
    public void StatusSwap_戦闘不能の味方は入れ替えに加わらない()
    {
        _statusEffectManager.TryApply(_user.Id, CreateBuff("使用者のバフ"));
        _statusEffectManager.TryApply(_allies[1].Id, CreateDebuff("攻撃力ダウン"));
        _allies[1].SetCurrentHp(0);
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var ability = CreateAbility<StatusSwapAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsTrue(HasEffect(_allies[1], "攻撃力ダウン"));
        Assert.IsFalse(HasEffect(_allies[1], "加速"));
        Assert.IsTrue(HasEffect(_user, "加速"));
    }

    // ---- 対象の一覧が空(全体攻撃で生きている対象が0人) ----

    // スティールショット: 対象の一覧が空なら何も奪わず、例外にもならない
    [Test]
    public void BuffSteal_対象の一覧が空なら何もしない()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var ability = CreateAbility<BuffStealAbilityDataAsset>();

        Assert.DoesNotThrow(() => Apply(ability));

        Assert.IsTrue(HasEffect(_enemies[0], "加速"));
        Assert.AreEqual(0, _statusEffectManager.GetActiveEffects(_user.Id).Count);
    }

    // ミラージュスワップ: 対象(敵)の一覧が空なら、敵のバフも味方のデバフも動かない(受け取る側がいない向きは何もしない)
    [Test]
    public void StatusSwap_対象の一覧が空なら何も動かない()
    {
        _statusEffectManager.TryApply(_allies[1].Id, CreateDebuff("攻撃力ダウン"));
        var ability = CreateAbility<StatusSwapAbilityDataAsset>();

        Assert.DoesNotThrow(() => Apply(ability));

        Assert.IsTrue(HasEffect(_allies[1], "攻撃力ダウン"));
    }

    // ミラージュスワップ: 対象の敵が全員戦闘不能なら、味方のデバフは味方に残る
    [Test]
    public void StatusSwap_対象の敵が全員戦闘不能なら味方のデバフは残る()
    {
        _statusEffectManager.TryApply(_allies[1].Id, CreateDebuff("攻撃力ダウン"));
        _enemies[0].SetCurrentHp(0);
        _enemies[1].SetCurrentHp(0);
        var ability = CreateAbility<StatusSwapAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.IsTrue(HasEffect(_allies[1], "攻撃力ダウン"));
    }

    // ---- ホワイトレーザー(BuffDispelAndDelayAbilityDataAsset) ----

    // 対象それぞれのバフを1つずつ消す
    [Test]
    public void BuffDispelAndDelay_対象それぞれのバフを1つずつ消す()
    {
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _statusEffectManager.TryApply(_enemies[1].Id, CreateBuff("攻撃力アップ"));
        _statusEffectManager.TryApply(_enemies[1].Id, CreateBuff("守備力アップ"));
        var ability = CreateAbility<BuffDispelAndDelayAbilityDataAsset>();

        Apply(ability, _enemies[0], _enemies[1]);

        Assert.AreEqual(0, _statusEffectManager.GetActiveEffects(_enemies[0].Id).Count);
        Assert.AreEqual(1, _statusEffectManager.GetActiveEffects(_enemies[1].Id).Count);
    }

    // ---- helpers ----

    void Apply(AbilityDataAsset ability, params CharacterStatus[] targets) =>
        ability.ApplyAdditionalEffect(_user.Id, targets.Select(t => t.Id).ToList(), _statusEffectManager, new TurnOrderCalculator(), _characters, new SystemRandomSource());

    bool HasEffect(CharacterStatus character, string name) => _statusEffectManager.GetActiveEffects(character.Id).Any(e => e.Name == name);

    T CreateAbility<T>() where T : AbilityDataAsset
    {
        var asset = ScriptableObject.CreateInstance<T>();
        _created.Add(asset);
        return asset;
    }

    BuffDataAsset CreateBuff(string name, int duration = 3)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.Silver;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    void CreateContext(int allyCount, int enemyCount)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            asset.Name = $"味方{i}";
            asset.Speed = 10f;
            asset.HP = 100;
            EnsureId(asset);
            _created.Add(asset);
            playerPairs.Add(new PlayerDataPositionPair(asset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            asset.Name = $"敵{i}";
            asset.Speed = 10f;
            asset.HP = 100;
            EnsureId(asset);
            _created.Add(asset);
            enemyPairs.Add(new EnemyDataPositionPair(asset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);

        _characters = battleMemberManager.Characters;
        _allies = _characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        _enemies = _characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
