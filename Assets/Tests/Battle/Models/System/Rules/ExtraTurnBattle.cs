using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using R3;
using UnityEngine;
using Object = UnityEngine.Object;

// 追加ターン(ticket-315)の BattleLoop テストが共有する、実際のゲームと同じ前提の対戦フィクスチャ。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/ターン進行.md・システム/アビリティ実行.md「属性弱点」「反撃（カウンター）」、
//       設計判断/ターン進行.md D-221〜D-223、設計判断/アビリティ実行.md D-224・D-225・D-229、設計判断/状態効果/個別効果.md D-226
// 実際のゲームと同じ前提にするため、キャラは BattleSetupData → BattleMemberManager が作った本物の CharacterStatus を使い、
// 使用者・対象・付与者が実在して生きていること(Idがあり、一覧にいて、重複しない)を作成時に確かめる。
// 全員 HP1000・攻撃力25・守備力0・耐性なしから始める。行動する側(Actor)は確実に先手を取り、威力15の技を1つ持つ
// (耐性0の1発は 25+15=40、耐性-0.5(弱点)なら 1.5倍の60)。
// EditModeでは UniTask.Yield(手番の終わりの次の周回)が進まないため、次の手番以降は検証しない。
// 設計書から決めきれず、こう仮定した点(実装とずれたらここだけ直せば済むよう、仮定はこのファイルに集める):
// - BattleLoop のコンストラクタは変更なし(既存の引数のまま)
// - 追加ターンの開始は、アビリティ選択の再開(プレイヤーなら BattleMenuManager.AbilitySelectElements が空でなくなる、敵なら2回目の技の要求)で観測する
//   (BeginExtraTurn を呼ぶ時点と、HPストッパーの通知・合計ダメージポップアップを待つ時点の前後関係は、設計書の文面からは決めきれないので観測に使わない)
public class ExtraTurnBattle : IDisposable
{
    public const int Hp = 1000;
    public const float AllAttack = 25f;
    public const string AttackName = "テスト用の攻撃";
    public const int NormalDamage = 40;
    public const int WeakDamage = 60;

    public class Options
    {
        // trueならプレイヤー(味方0)が、falseなら敵(敵0)が先に行動する
        public bool PlayerActs = true;
        public int PlayerCount = 2;
        public int EnemyCount = 1;
        public AttributeType Attribute = AttributeType.Fire;
        public AbilityTarget Target = AbilityTarget.Single;
        public int AttackCount = 1;
        public AbilityEffectType EffectType = AbilityEffectType.Damage;
        // 0より大きければ、敵0にこのHPで止まるHPストッパー(解除されない)を付ける
        public int Enemy0StopHp = 0;
        // 行動する側に持たせる特殊パラメータ(ボルテージ)。nullなら持たない
        public SpecialParameterDataAsset ActorParameter;
        // nullでなければ、行動する側の技を Attribute などから組み立てずにこのアセットにする(Name は AttackName にそろえること)。破棄はフィクスチャが行う
        public AbilityDataAsset Ability;
    }

    public BattleLoop Loop { get; }
    public BattleMenuManager Menu { get; }
    public TurnManager TurnManager { get; }
    public StatusEffectManager Manager { get; }
    public AbilityMotionState State { get; }
    public SpecialParameterManager SpecialParameterManager { get; }
    public HpStopperReleaseNoticeState StopperNotice { get; }
    public TotalDamagePopupState TotalDamage { get; }
    public List<CharacterStatus> Players { get; }
    public List<CharacterStatus> Enemies { get; }
    public CharacterStatus Actor { get; }
    public int AbilityCount { get; }
    public CounterAssets Counters { get; } = new CounterAssets();

    // 出た要求を出た順に記録する
    public List<AbilityMotionRequest> Requests { get; } = new();
    // EndTurn(手番の終わり)を迎えたキャラを順に記録する
    public List<CharacterStatus> Ended { get; } = new();

    readonly Options _options;
    readonly List<Object> _created;
    readonly List<IDisposable> _disposables = new();
    readonly SpecialParameterTriggerSystem _triggerSystem;
    CancellationTokenSource _cts;
    UniTask<BattleResult> _runTask;

    ExtraTurnBattle(
        Options options, BattleLoop loop, BattleMenuManager menu, TurnManager turnManager, StatusEffectManager manager, AbilityMotionState state,
        SpecialParameterManager specialParameterManager, HpStopperReleaseNoticeState stopperNotice, TotalDamagePopupState totalDamage,
        IReadOnlyList<CharacterStatus> characters, SpecialParameterTriggerSystem triggerSystem, List<Object> created)
    {
        _options = options;
        Loop = loop;
        Menu = menu;
        TurnManager = turnManager;
        Manager = manager;
        State = state;
        SpecialParameterManager = specialParameterManager;
        StopperNotice = stopperNotice;
        TotalDamage = totalDamage;
        Players = characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        Enemies = characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        Actor = options.PlayerActs ? Players[0] : Enemies[0];
        AbilityCount = 1;
        _triggerSystem = triggerSystem;
        _created = created;
    }

    public static ExtraTurnBattle Create(Options options = null)
    {
        options ??= new Options();
        var created = new List<Object>();

        var ability = options.Ability != null ? options.Ability : ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = AttackName;
        ability.Power = 15f;
        ability.AttackCount = options.AttackCount;
        ability.Attribute = options.Attribute;
        ability.Target = options.Target;
        ability.EffectType = options.EffectType;
        ability.ActivationConditions = Array.Empty<AbilityActivationConditionDataAsset>();
        created.Add(ability);

        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < options.PlayerCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            asset.Name = $"味方{i}";
            asset.Speed = options.PlayerActs ? (i == 0 ? 100f : 1f) : 1f + i;
            asset.HP = Hp;
            if (options.PlayerActs && i == 0)
            {
                asset.Abilities = new List<AbilityDataAsset> { ability };
                if (options.ActorParameter != null)
                {
                    asset.SpecialParameters = new List<SpecialParameterDataAsset> { options.ActorParameter };
                }
            }
            EnsureId(asset);
            created.Add(asset);
            playerPairs.Add(new PlayerDataPositionPair(asset, i));
        }

        var releaseCondition = ScriptableObject.CreateInstance<NeverReleaseCondition>();
        created.Add(releaseCondition);
        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < options.EnemyCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            asset.Name = $"敵{i}";
            asset.Speed = !options.PlayerActs && i == 0 ? 100f : 10f;
            asset.HP = Hp;
            if (!options.PlayerActs && i == 0)
            {
                asset.Abilities = new List<AbilityDataAsset> { ability };
                if (options.ActorParameter != null)
                {
                    asset.SpecialParameters = new List<SpecialParameterDataAsset> { options.ActorParameter };
                }
            }
            if (i == 0 && options.Enemy0StopHp > 0)
            {
                asset.HpStoppers = new List<HpStopperSetting>
                {
                    new HpStopperSetting { StopHp = options.Enemy0StopHp, ReleaseConditions = new[] { releaseCondition }, ActivationMessage = "HPストッパーが発動した！", ReleaseMessage = "HPストッパーが解除された！" },
                };
            }
            EnsureId(asset);
            created.Add(asset);
            enemyPairs.Add(new EnemyDataPositionPair(asset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(turnManager, battleMemberManager);
        var menu = new BattleMenuManager();
        var state = new AbilityMotionState();
        var specialParameterManager = new SpecialParameterManager();
        var triggerSystem = new SpecialParameterTriggerSystem(turnManager, battleMemberManager, specialParameterManager);
        var stopperNotice = new HpStopperReleaseNoticeState();
        var totalDamage = new TotalDamagePopupState();
        var loop = new BattleLoop(
            turnManager, battleMemberManager, menu, manager, specialParameterManager, new TurnOrderCalculator(), CreateFinishedIntroState(), state,
            new HpStopperManager(battleMemberManager, state, null, null), stopperNotice, totalDamage);

        foreach (var character in battleMemberManager.Characters)
        {
            character.SetCurrentHp(Hp);
            character.Attack = AllAttack;
            character.Defense = 0f;
            character.AttributeResistance = new List<AttributeTypeResistanceEntry>();
            character.AttackTypeResistance = new List<AttackTypeResistanceEntry>();
        }

        var battle = new ExtraTurnBattle(options, loop, menu, turnManager, manager, state, specialParameterManager, stopperNotice, totalDamage,
            battleMemberManager.Characters, triggerSystem, created);
        battle.AssertParticipants(battleMemberManager.Characters.ToArray());
        battle._disposables.Add(state.OnMotionRequested.Subscribe(battle.Requests.Add));
        turnManager.TurnEnded += battle.Ended.Add;
        return battle;
    }

    // 使用者・対象・付与者が、この対戦に実在する(Idがあり、一覧にいて、重複しない)生きたキャラであることを確かめる
    public void AssertParticipants(params CharacterStatus[] participants)
    {
        var all = Players.Concat(Enemies).ToList();
        foreach (var participant in participants)
        {
            Assert.IsNotNull(participant, "前提: 参加者がnull");
            Assert.IsFalse(string.IsNullOrEmpty(participant.Id), $"前提: {participant.Name} のIdが空");
            Assert.IsTrue(all.Contains(participant), $"前提: {participant.Name} が対戦のキャラ一覧に居ない");
            Assert.IsTrue(participant.IsAlive, $"前提: {participant.Name} が生きていない(HP0)");
        }
        Assert.AreEqual(all.Count, all.Select(c => c.Id).Distinct().Count(), "前提: キャラのIdが重複している");
    }

    // ---- 効果の付与 ----

    // 三日月の兜(持続ターンは既定2)を owner に付ける(付けたキャラ=本人)
    public ExtraTurnOnWeaknessBuffDataAsset GiveHelm(CharacterStatus owner, int duration = 2)
    {
        AssertParticipants(owner);
        var helm = CreateHelm(duration);
        Assert.IsTrue(Manager.TryApply(owner.Id, helm, owner), "前提: 三日月の兜が付かなかった");
        return helm;
    }

    // 三日月の兜のアセットを作る(誰にも付けない。憑依斬のように、技が自分に付けるバフとして使う場面向け)
    public ExtraTurnOnWeaknessBuffDataAsset CreateHelm(int duration = 2)
    {
        var helm = ScriptableObject.CreateInstance<ExtraTurnOnWeaknessBuffDataAsset>();
        helm.Name = "三日月の兜";
        helm.DurationTurns = duration;
        helm.Frame = EffectFrame.Silver;
        helm.Category = BuffCategory.Other;
        _created.Add(helm);
        return helm;
    }

    // 反撃の構えを owner に付ける(付けたキャラ=本人)
    public CounterStanceBuffDataAsset GiveCounterStance(CharacterStatus owner)
    {
        AssertParticipants(owner);
        var stance = Counters.CreateCounterStance(Counters.CreateCounterAbility());
        Assert.IsTrue(Manager.TryApply(owner.Id, stance, owner), "前提: 反撃の構えが付かなかった");
        return stance;
    }

    // 絶対の大魔導士(トラップの誘発)を owner に付ける
    public void GiveTrapTrigger(CharacterStatus owner)
    {
        AssertParticipants(owner);
        var buff = ScriptableObject.CreateInstance<TrapTriggerBuffDataAsset>();
        buff.Name = "絶対の大魔導士";
        buff.DurationTurns = 5;
        buff.Frame = EffectFrame.Gold;
        _created.Add(buff);
        Assert.IsTrue(Manager.TryApply(owner.Id, buff, owner), "前提: 絶対の大魔導士が付かなかった");
    }

    // bearer にトラップを付ける(付与者 source は生きた別のキャラ)。単体(Self)または全体(AllOfTeam)・攻撃回数1・威力 basePower
    public TrapDebuffDataAsset GiveTrap(CharacterStatus bearer, CharacterStatus source, string name, TrapScope scope = TrapScope.Self, float basePower = 10f)
    {
        AssertParticipants(bearer, source);
        var baseAbility = ScriptableObject.CreateInstance<AbilityDataAsset>();
        baseAbility.Name = name + "の元のアビリティ";
        baseAbility.Power = basePower;
        baseAbility.AttackCount = 1;
        baseAbility.Attribute = AttributeType.Thunder;
        baseAbility.AttackType = AttackType.Magic;
        baseAbility.Target = scope == TrapScope.Self ? AbilityTarget.Single : AbilityTarget.All;
        _created.Add(baseAbility);

        var trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
        trap.Name = name;
        trap.DurationTurns = 3;
        trap.Frame = EffectFrame.None;
        trap.Category = DebuffCategory.Trap;
        trap.BaseAbility = baseAbility;
        trap.Scope = scope;
        _created.Add(trap);
        Assert.IsTrue(Manager.TryApply(bearer.Id, trap, source), "前提: トラップが付かなかった");
        return trap;
    }

    // 風の恵み(手番の最初に回復する。持続4ターン)を owner に付ける(付与者 healer は生きた別のキャラ)
    public TurnStartHealBuffDataAsset GiveTurnStartHeal(CharacterStatus owner, CharacterStatus healer)
    {
        AssertParticipants(owner, healer);
        var asset = ScriptableObject.CreateInstance<TurnStartHealBuffDataAsset>();
        asset.Name = "風の恵み";
        asset.DurationTurns = 4;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        Assert.IsTrue(Manager.TryApply(owner.Id, asset, healer), "前提: 風の恵みが付かなかった");
        return asset;
    }

    // ---- 進行 ----

    // 戦闘を開始する(最初の手番が始まり、プレイヤーならアビリティ選択の入力待ちまで、敵なら技の要求まで進む)
    public void Start()
    {
        _cts = new CancellationTokenSource();
        _runTask = Loop.RunAsync(_cts.Token);
    }

    // プレイヤーがアビリティ(0番)を敵0に確定する
    public void ConfirmAttack() => Menu.Confirm(abilityIndex: 0, enemyTargetIndex: 0);

    // 1つの要求のモーションを最後まで進める(ヒットの反映 → 終了)。AbilityMotionState は1度に1つの要求が前提
    public void PlayMotion(int hits = 1)
    {
        for (var i = 0; i < hits; i++)
        {
            State.NotifyHit();
        }
        State.NotifyMotionFinished();
    }

    // アビリティ選択が始まっている(一覧が空でない)か
    public bool IsSelecting => Menu.AbilitySelectElements.CurrentValue.Count > 0;

    // 技の要求(行為者が Actor の AttackName)の件数
    public int ActorAttackCount => Requests.Count(r => r.ActorId == Actor.Id && r.AbilityName == AttackName);

    // キャンセルして後始末する。勝敗が決まって正常終了していてもよい
    public async Task StopAsync()
    {
        _cts.Cancel();
        try
        {
            await _runTask;
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        _cts?.Dispose();
        foreach (var disposable in _disposables)
        {
            disposable.Dispose();
        }
        _triggerSystem.Dispose();
        Counters.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    static BattleIntroState CreateFinishedIntroState()
    {
        var introState = new BattleIntroState();
        introState.NotifyFinished();
        return introState;
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // 解除されないHPストッパー用の解除条件
    class NeverReleaseCondition : HpStopperReleaseCondition
    {
        public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) => false;
    }
}
