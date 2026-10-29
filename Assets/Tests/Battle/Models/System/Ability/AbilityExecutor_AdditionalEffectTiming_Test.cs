using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;

// アビリティの追加効果(ApplyAdditionalEffect)が、AbilityExecutor.Executeの時点ではなく、
// AbilityMotionState.NotifyAdditionalEffect(無ければNotifyMotionFinishedの終了通知の前)で1回だけ起きることを、設計書に沿って検証する。
// 根拠: Spec-Documents システム/アビリティ実行.md「追加効果の発動タイミング」「気をつける点」「テストで保証されている挙動」、
//       設計判断/アビリティ実行.md D-168(追加効果を遅らせる)・D-169(対象の一覧を受け取って1回だけ呼ぶ)
// 設計書に無い前提(シグネチャ):
//   AbilityDataAsset.ApplyAdditionalEffect(string userId, IReadOnlyList<string> targetIds,
//       StatusEffectManager statusEffectManager, TurnOrderCalculator turnOrderCalculator, IReadOnlyList<CharacterStatus> characters)
//   AbilityMotionState.NotifyAdditionalEffect() (引数なし)
public class AbilityExecutor_AdditionalEffectTiming_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _user;
    List<CharacterStatus> _enemies;
    IReadOnlyList<CharacterStatus> _characters;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext(enemyCount: 2);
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

    // ---- 発動のタイミング ----

    // Executeを呼んだだけでは、追加効果はまだ起きない
    [Test]
    public void Execute_直後は追加効果が起きない()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);

        Execute(ability);

        Assert.AreEqual(0, ability.CallCount);
    }

    // ヒットの通知(NotifyHit)だけでは、追加効果はまだ起きない
    [Test]
    public void NotifyHit_では追加効果が起きない()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(0, ability.CallCount);
    }

    // NotifyAdditionalEffectが呼ばれた時点で、追加効果が1回起きる
    [Test]
    public void NotifyAdditionalEffect_で追加効果が1回起きる()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(1, ability.CallCount);
    }

    // NotifyAdditionalEffectが2回呼ばれても、追加効果は1回しか起きない
    [Test]
    public void NotifyAdditionalEffect_2回目は何もしない()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);
        _abilityMotionState.NotifyAdditionalEffect();

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(1, ability.CallCount);
    }

    // NotifyAdditionalEffectの2回目では警告(Debug.LogWarning)が出る(クリップにイベントを2つ置いた設定ミスに気づけるように)
    [Test]
    public void NotifyAdditionalEffect_2回目は警告を出す()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);
        _abilityMotionState.NotifyAdditionalEffect();

        LogAssert.Expect(LogType.Warning, new Regex(".+"));
        _abilityMotionState.NotifyAdditionalEffect();
    }

    // NotifyAdditionalEffectで発動済みなら、NotifyMotionFinishedでもう一度起きることは無い
    [Test]
    public void NotifyMotionFinished_発動済みなら再度起きない()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyAdditionalEffect();

        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, ability.CallCount);
    }

    // NotifyAdditionalEffectが呼ばれないままNotifyMotionFinishedが来たら、そこで追加効果が1回起きる(イベントの置き忘れでも効果は消えない)
    [Test]
    public void NotifyMotionFinished_未発動ならそこで追加効果が起きる()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);
        _abilityMotionState.NotifyHit();

        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, ability.CallCount);
    }

    // NotifyMotionFinishedで発動するときは、OnMotionFinished(終了の通知)が流れるより前に発動している
    [Test]
    public void NotifyMotionFinished_終了の通知より前に追加効果が起きる()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);
        _abilityMotionState.NotifyHit();
        var callCountAtFinished = new List<int>();
        using var subscription = _abilityMotionState.OnMotionFinished.Subscribe(_ => callCountAtFinished.Add(ability.CallCount));

        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(new List<int> { 1 }, callCountAtFinished);
    }

    // 追加効果が終了時に起きる場合でも、OnMotionFinishedは1回だけ流れる
    [Test]
    public void NotifyMotionFinished_未発動でも終了の通知は1回だけ流れる()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);
        _abilityMotionState.NotifyHit();
        var finishedCount = 0;
        using var subscription = _abilityMotionState.OnMotionFinished.Subscribe(_ => finishedCount++);

        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, finishedCount);
    }

    // 1つ前のモーションの追加効果は、次のアビリティのモーションで再び起きない
    [Test]
    public void 前のモーションの追加効果は次のモーションで再び起きない()
    {
        var first = CreateTrackingAbility(AbilityTarget.Single);
        Execute(first);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyMotionFinished();
        var second = CreateAbility(AbilityTarget.Single);

        Execute(second);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyAdditionalEffect();
        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, first.CallCount);
    }

    // 同じアビリティを続けて使えば、モーションごとに1回ずつ追加効果が起きる
    [Test]
    public void 同じアビリティを2回使うと追加効果も2回起きる()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyAdditionalEffect();
        _abilityMotionState.NotifyMotionFinished();

        Execute(ability);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyAdditionalEffect();
        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(2, ability.CallCount);
    }

    // ---- 追加効果の無いアビリティ ----

    // 追加効果の無いアビリティでは、NotifyAdditionalEffectとNotifyMotionFinishedを呼んでも状態効果の一覧は変わらない
    [Test]
    public void 追加効果の無いアビリティでは何も起きない()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        Execute(ability);
        var changed = new List<string>();
        using var subscription = _statusEffectManager.EffectsChanged.Subscribe(id => changed.Add(id));

        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyAdditionalEffect();
        _abilityMotionState.NotifyMotionFinished();

        CollectionAssert.IsEmpty(changed);
    }

    // 追加効果の無いアビリティでも、終了の通知はいつもどおり1回流れる
    [Test]
    public void 追加効果の無いアビリティでも終了の通知は流れる()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        Execute(ability);
        var finishedCount = 0;
        using var subscription = _abilityMotionState.OnMotionFinished.Subscribe(_ => finishedCount++);

        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, finishedCount);
    }

    // ---- ApplyAdditionalEffectの呼ばれ方(D-169) ----

    // 対象が複数の全体アビリティでも、ApplyAdditionalEffectは1回だけ呼ばれる
    [Test]
    public void 全体アビリティでもApplyAdditionalEffectは1回だけ呼ばれる()
    {
        var ability = CreateTrackingAbility(AbilityTarget.All);
        Execute(ability);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(1, ability.CallCount);
    }

    // ApplyAdditionalEffectには、対象全員のIDの一覧が渡る
    [Test]
    public void ApplyAdditionalEffectに対象全員のIDの一覧が渡る()
    {
        var ability = CreateTrackingAbility(AbilityTarget.All);
        Execute(ability);

        _abilityMotionState.NotifyAdditionalEffect();

        CollectionAssert.AreEquivalent(_enemies.Select(e => e.Id).ToList(), ability.LastTargetIds);
    }

    // ApplyAdditionalEffectには、使用者のIDが渡る
    [Test]
    public void ApplyAdditionalEffectに使用者のIDが渡る()
    {
        var ability = CreateTrackingAbility(AbilityTarget.All);
        Execute(ability);

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(_user.Id, ability.LastUserId);
    }

    // 単体アビリティでは、選んだ対象1人だけの一覧が渡る
    [Test]
    public void 単体アビリティでは選んだ対象だけの一覧が渡る()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        Execute(ability, _enemies[1]);

        _abilityMotionState.NotifyAdditionalEffect();

        CollectionAssert.AreEqual(new List<string> { _enemies[1].Id }, ability.LastTargetIds);
    }

    // 全体アビリティで生きている対象が0人でも、ApplyAdditionalEffectは空の一覧で1回呼ばれる
    [Test]
    public void 対象が0人でもApplyAdditionalEffectは空の一覧で1回呼ばれる()
    {
        foreach (var enemy in _enemies)
        {
            enemy.SetCurrentHp(0);
        }
        var ability = CreateTrackingAbility(AbilityTarget.All);
        Execute(ability);

        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, ability.CallCount);
        CollectionAssert.IsEmpty(ability.LastTargetIds);
    }

    // ---- 未発動のまま次の要求が来た場合(破棄して警告) ----

    // 前の追加効果が未発動のまま次のRequestMotionが来たら、前の追加効果は破棄され、その後どの通知でも発動しない
    [Test]
    public void 未発動のまま次の要求が来たら前の追加効果は破棄される()
    {
        var first = CreateTrackingAbility(AbilityTarget.Single);
        Execute(first);
        _abilityMotionState.NotifyHit();
        var second = CreateAbility(AbilityTarget.Single);

        Execute(second);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyAdditionalEffect();
        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(0, first.CallCount);
    }

    // 前の追加効果が未発動のまま次のRequestMotionが来たら、警告(Debug.LogWarning)が出る
    [Test]
    public void 未発動のまま次の要求が来たら警告を出す()
    {
        var first = CreateTrackingAbility(AbilityTarget.Single);
        Execute(first);
        _abilityMotionState.NotifyHit(); // ヒットは消化済みにして、未消化ヒットの警告と混ざらないようにする
        var second = CreateAbility(AbilityTarget.Single);

        LogAssert.Expect(LogType.Warning, new Regex(".+"));
        Execute(second);
    }

    // 未発動の追加効果が破棄されても、次のアビリティの追加効果は普通に1回起きる
    [Test]
    public void 前の追加効果が破棄されても次の追加効果は起きる()
    {
        var first = CreateTrackingAbility(AbilityTarget.Single);
        Execute(first);
        _abilityMotionState.NotifyHit();
        var second = CreateTrackingAbility(AbilityTarget.Single);

        Execute(second);
        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(0, first.CallCount);
        Assert.AreEqual(1, second.CallCount);
    }

    // ---- 発動するものが無いときのNotifyAdditionalEffect(何もせず警告) ----

    // 追加効果の無いアビリティのモーション中にNotifyAdditionalEffectが来たら、警告を出す
    [Test]
    public void NotifyAdditionalEffect_追加効果の無いアビリティでは警告を出す()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        Execute(ability);

        LogAssert.Expect(LogType.Warning, new Regex(".+"));
        _abilityMotionState.NotifyAdditionalEffect();
    }

    // 一度もRequestMotionが来ていないときにNotifyAdditionalEffectが来ても、例外にならず警告だけ出す
    [Test]
    public void NotifyAdditionalEffect_要求の前に呼ばれても警告だけで例外にならない()
    {
        var abilityMotionState = new AbilityMotionState();

        LogAssert.Expect(LogType.Warning, new Regex(".+"));
        Assert.DoesNotThrow(() => abilityMotionState.NotifyAdditionalEffect());
    }

    // ---- 自身のバフ・デバフ付与は遅れない ----

    // アビリティ自身のバフ付与(TriggeredBuffs)は、Executeの直後に付いている(遅れるのは追加効果だけ)
    [Test]
    public void TriggeredBuffs_はExecute直後に付く()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        ability.TriggeredBuffs = new[] { CreateBuff("加速") };

        Execute(ability);

        Assert.IsTrue(_statusEffectManager.GetActiveEffects(_user.Id).Any(e => e.Name == "加速"));
    }

    // アビリティ自身のデバフ付与(TriggeredDebuffs)は、Executeの直後に対象へ付いている(遅れるのは追加効果だけ)
    [Test]
    public void TriggeredDebuffs_はExecute直後に付く()
    {
        var ability = CreateTrackingAbility(AbilityTarget.Single);
        ability.TriggeredDebuffs = new[] { CreateDebuff("攻撃力ダウン") };

        Execute(ability, _enemies[0]);

        Assert.IsTrue(_statusEffectManager.GetActiveEffects(_enemies[0].Id).Any(e => e.Name == "攻撃力ダウン"));
    }

    // ---- 実際の派生アセットでの発動タイミング ----

    // スティールショット: Executeの直後はまだ対象のバフを奪っていない
    [Test]
    public void スティールショット_Execute直後はまだ奪っていない()
    {
        var ability = CreateAbility<BuffStealAbilityDataAsset>(AbilityTarget.Single, power: 1f);
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        Execute(ability, _enemies[0]);

        Assert.IsTrue(_statusEffectManager.GetActiveEffects(_enemies[0].Id).Any(e => e.Name == "加速"));
        Assert.IsFalse(_statusEffectManager.GetActiveEffects(_user.Id).Any(e => e.Name == "加速"));
    }

    // スティールショット: NotifyAdditionalEffectの時点で対象のバフを奪う
    [Test]
    public void スティールショット_NotifyAdditionalEffectで奪う()
    {
        var ability = CreateAbility<BuffStealAbilityDataAsset>(AbilityTarget.Single, power: 1f);
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        Execute(ability, _enemies[0]);
        _abilityMotionState.NotifyHit();

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.IsFalse(_statusEffectManager.GetActiveEffects(_enemies[0].Id).Any(e => e.Name == "加速"));
        Assert.IsTrue(_statusEffectManager.GetActiveEffects(_user.Id).Any(e => e.Name == "加速"));
    }

    // スティールショット: 撃った弾で対象が倒れたら、追加効果の瞬間にはもう奪わない
    [Test]
    public void スティールショット_ヒットで倒れた対象からは奪わない()
    {
        var ability = CreateAbility<BuffStealAbilityDataAsset>(AbilityTarget.Single, power: 1000f);
        _statusEffectManager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        Execute(ability, _enemies[0]);
        _abilityMotionState.NotifyHit();
        Assert.IsFalse(_enemies[0].IsAlive, "前提: ヒットで対象が戦闘不能になっている");

        _abilityMotionState.NotifyAdditionalEffect();

        Assert.IsTrue(_statusEffectManager.GetActiveEffects(_enemies[0].Id).Any(e => e.Name == "加速"));
        Assert.IsFalse(_statusEffectManager.GetActiveEffects(_user.Id).Any(e => e.Name == "加速"));
    }

    // ---- helpers ----

    void Execute(AbilityDataAsset ability, CharacterStatus selectedTarget = null) =>
        AbilityExecutor.Execute(ability, _user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, selectedTarget);

    TrackingAbilityDataAsset CreateTrackingAbility(AbilityTarget target) => CreateAbility<TrackingAbilityDataAsset>(target, power: 1f);

    AbilityDataAsset CreateAbility(AbilityTarget target) => CreateAbility<AbilityDataAsset>(target, power: 1f);

    T CreateAbility<T>(AbilityTarget target, float power) where T : AbilityDataAsset
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.Name = typeof(T).Name;
        asset.Power = power;
        asset.AttackCount = 1;
        asset.Target = target;
        _created.Add(asset);
        return asset;
    }

    BuffDataAsset CreateBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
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

    void CreateContext(int enemyCount)
    {
        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.Speed = 10f;
        playerAsset.HP = 100;
        EnsureId(playerAsset);
        _created.Add(playerAsset);

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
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
        battleSetupData.Set(new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) }, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        _turnOrderCalculator = new TurnOrderCalculator();
        var turnManager = new TurnManager(battleMemberManager, _turnOrderCalculator);
        _statusEffectManager = new StatusEffectManager(turnManager, battleMemberManager);
        _specialParameterManager = new SpecialParameterManager();

        _characters = battleMemberManager.Characters;
        _user = _characters.First(c => c.Team == CharacterTeam.Player);
        _enemies = _characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // ApplyAdditionalEffectの呼び出し回数と引数を記録するテスト用アビリティ
    class TrackingAbilityDataAsset : AbilityDataAsset
    {
        public int CallCount { get; private set; }
        public string LastUserId { get; private set; }
        public List<string> LastTargetIds { get; private set; }

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            CallCount++;
            LastUserId = userId;
            LastTargetIds = targetIds.ToList();
        }
    }
}
