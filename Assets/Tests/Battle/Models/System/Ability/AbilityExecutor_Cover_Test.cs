using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// かばう: 敵の単体攻撃の対象にかばうが付いていると、AbilityExecutor が対象そのものをかばうキャラにすり替えることの検証。
// 根拠: Spec-Documents システム/アビリティ実行.md(「かばう」の節・全体の流れ・登場クラス AbilityExecutor/AbilityMotionRequest/AbilityCover・
//       テストで保証されている挙動)、設計判断/アビリティ実行.md D-188(対象解決の直後にすり替え、ダメージ・デバフ・追加効果・FocusTarget をすべてすり替え後で決める)・
//       D-189(かばう組を AbilityMotionRequest.Cover に載せる)、システム/状態効果/README.md(かばう・FindCoverer)、設計判断/状態効果/README.md D-186・D-187
// 設計書から決めきれず、こう仮定した点:
// - AbilityMotionRequest.Cover は AbilityCover 型で、AbilityCover は参照型(クラス)。かばわないときは null
// - AbilityCover.Coverer / AbilityCover.Covered は CharacterStatus 型(FocusTarget・ActiveStatusEffect.Source と同じ)
// - かばうは、守られる味方にかばう(BuffCategory.Cover のバフ)を StatusEffectManager.TryApply で付け、付けたキャラ(Source)に騎士を渡すことで用意する
//   (回転斬りの付け方そのものは AbilityExecutor_TriggeredBuffRecipient_Test で検証する)
// - 敵の手番の Execute には、敵AIが選んだ対象が selectedTarget として渡る(BattleLoop の現状の呼び方)
public class AbilityExecutor_Cover_Test
{
    const float EnemyAttack = 20f;
    const float AbilityPower = 10f;
    const float CoveredDefense = 0f;
    const float KnightDefense = 15f;
    const int ExpectedKnightDamage = 15;   // 10 + 20 - 15
    const int ExpectedCoveredDamage = 30;  // 10 + 20 - 0

    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _covered;  // かばうが付いている味方
    CharacterStatus _knight;   // かばうを付けた騎士
    CharacterStatus _healer;   // 味方からの技の使い手
    CharacterStatus _enemy;
    IReadOnlyList<CharacterStatus> _characters;
    BuffDataAsset _coverBuff;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext();
        _abilityMotionState = new AbilityMotionState();
        _coverBuff = CreateBuff("かばう", BuffCategory.Cover);
        _statusEffectManager.TryApply(_covered.Id, _coverBuff, _knight);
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

    // ---- 敵の単体攻撃をかばう: 対象のすり替え ----

    // 敵の単体攻撃の対象にかばうが付いていると、すべてのヒットの対象が騎士になる(多段ヒット)
    [Test]
    public void Execute_敵の単体攻撃ではヒット内訳の対象がすべて騎士になる()
    {
        var ability = CreateAbility(AbilityTarget.Single, attackCount: 3);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreEqual(3, request.Hits.Count);
        Assert.IsTrue(request.Hits.All(h => h.TargetDamages.Count == 1 && h.TargetDamages[0].Target == _knight));
    }

    // かばったとき、ヒット内訳に守られた味方は1度も出てこない
    [Test]
    public void Execute_敵の単体攻撃ではヒット内訳に守られた味方が出てこない()
    {
        var ability = CreateAbility(AbilityTarget.Single, attackCount: 3);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsFalse(request.Hits.SelectMany(h => h.TargetDamages).Any(d => d.Target == _covered));
    }

    // 狙う相手(FocusTarget)は、敵が選んだ味方ではなく騎士になる
    [Test]
    public void Execute_敵の単体攻撃では狙う相手が騎士になる()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreSame(_knight, request.FocusTarget);
    }

    // 選択が無い(対象の先頭が守られた味方になる)ときも、狙う相手は騎士になる
    [Test]
    public void Execute_選択が無く先頭が守られた味方でも狙う相手は騎士になる()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, selectedTarget: null);

        Assert.AreSame(_knight, request.FocusTarget);
    }

    // ダメージは騎士の守備力で計算される(守られた味方の守備力ではない)
    [Test]
    public void Execute_ダメージは騎士の守備力で計算される()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreEqual(ExpectedKnightDamage, request.Hits[0].TargetDamages[0].Damage);
    }

    // ダメージは騎士の属性耐性で計算される(守られた味方は耐性なし、騎士は火耐性20%: 15 × 0.8 = 12)
    [Test]
    public void Execute_ダメージは騎士の属性耐性で計算される()
    {
        _knight.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.2f },
        };
        var ability = CreateAbility(AbilityTarget.Single);
        ability.Attribute = AttributeType.Fire;

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreEqual(12, request.Hits[0].TargetDamages[0].Damage);
    }

    // ヒットを反映すると、HPが減るのは騎士で、守られた味方のHPは減らない
    [Test]
    public void NotifyHit_かばったとき守られた味方のHPは減らず騎士のHPが減る()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        ExecuteAndCaptureRequest(ability, _enemy, _covered);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(100, _covered.CurrentHp.CurrentValue, "守られた味方のHPが減っている");
        Assert.AreEqual(100 - ExpectedKnightDamage, _knight.CurrentHp.CurrentValue, "騎士のHPが想定どおり減っていない");
    }

    // 攻撃のデバフ(TriggeredDebuffs)は騎士に付く
    [Test]
    public void Execute_攻撃のデバフは騎士に付く()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        ability.TriggeredDebuffs = new[] { CreateDebuff("攻撃力ダウン") };

        ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsTrue(HasEffect(_knight, "攻撃力ダウン"));
    }

    // 攻撃のデバフ(TriggeredDebuffs)は守られた味方には付かない
    [Test]
    public void Execute_攻撃のデバフは守られた味方には付かない()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        ability.TriggeredDebuffs = new[] { CreateDebuff("攻撃力ダウン") };

        ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsFalse(HasEffect(_covered, "攻撃力ダウン"));
    }

    // 追加効果(ApplyAdditionalEffect)に渡る対象は騎士だけになる
    [Test]
    public void 追加効果に渡る対象は騎士だけになる()
    {
        var ability = CreateAbility<TrackingAbilityDataAsset>(AbilityTarget.Single, attackCount: 1);
        ExecuteAndCaptureRequest(ability, _enemy, _covered);

        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyMotionFinished();

        Assert.AreEqual(1, ability.CallCount, "前提: 追加効果が1回発動している");
        CollectionAssert.AreEqual(new[] { _knight.Id }, ability.LastTargetIds);
    }

    // ---- かばう組(AbilityMotionRequest.Cover) ----

    // かばったとき、要求のかばう組のかばうキャラ(Coverer)は騎士
    [Test]
    public void Execute_かばったときかばう組のCovererは騎士()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsNotNull(request.Cover);
        Assert.AreSame(_knight, request.Cover.Coverer);
    }

    // かばったとき、要求のかばう組のかばわれた味方(Covered)は、敵が狙った味方
    [Test]
    public void Execute_かばったときかばう組のCoveredは狙われた味方()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsNotNull(request.Cover);
        Assert.AreSame(_covered, request.Cover.Covered);
    }

    // ---- かばっても効果は消えない ----

    // かばった後(モーション終了まで進めても)、守られた味方のかばうは残っている
    [Test]
    public void かばった後もかばうの効果は残る()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        ExecuteAndCaptureRequest(ability, _enemy, _covered);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyMotionFinished();

        Assert.IsTrue(HasEffect(_covered, "かばう"));
    }

    // 1度かばった後に、もう一度同じ味方が狙われても、また騎士がかばう
    [Test]
    public void 二度目に狙われたときも騎士がかばう()
    {
        var ability = CreateAbility(AbilityTarget.Single);
        ExecuteAndCaptureRequest(ability, _enemy, _covered);
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyMotionFinished();

        var second = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreSame(_knight, second.Hits[0].TargetDamages[0].Target);
    }

    // ---- かばわないとき: 全体攻撃 ----

    // 敵の全体攻撃では、守られた味方もそのまま対象に入る(騎士にすり替わらない)
    [Test]
    public void Execute_敵の全体攻撃では守られた味方がそのまま対象に入る()
    {
        var ability = CreateAbility(AbilityTarget.All);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsTrue(request.Hits[0].TargetDamages.Any(d => d.Target == _covered));
    }

    // 敵の全体攻撃では、守られた味方へのダメージは守られた味方自身の守備力で計算される
    [Test]
    public void Execute_敵の全体攻撃では守られた味方のダメージは本人の守備力で計算される()
    {
        var ability = CreateAbility(AbilityTarget.All);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreEqual(ExpectedCoveredDamage, request.Hits[0].TargetDamages.Single(d => d.Target == _covered).Damage);
    }

    // 敵の全体攻撃では、かばう組は null
    [Test]
    public void Execute_敵の全体攻撃ではかばう組はnull()
    {
        var ability = CreateAbility(AbilityTarget.All);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsNull(request.Cover);
    }

    // ---- かばわないとき: 味方からの技 ----

    // 味方からの単体の技(SingleAlly)では、守られた味方がそのまま対象になる
    [Test]
    public void Execute_味方からの技では守られた味方がそのまま対象になる()
    {
        var ability = CreateAbility(AbilityTarget.SingleAlly);

        var request = ExecuteAndCaptureRequest(ability, _healer, _covered);

        Assert.AreSame(_covered, request.Hits[0].TargetDamages.Single().Target);
    }

    // 味方からの単体の技(SingleAlly)では、狙う相手も守られた味方のまま
    [Test]
    public void Execute_味方からの技では狙う相手は守られた味方のまま()
    {
        var ability = CreateAbility(AbilityTarget.SingleAlly);

        var request = ExecuteAndCaptureRequest(ability, _healer, _covered);

        Assert.AreSame(_covered, request.FocusTarget);
    }

    // 味方からの単体の技(SingleAlly)では、かばう組は null
    [Test]
    public void Execute_味方からの技ではかばう組はnull()
    {
        var ability = CreateAbility(AbilityTarget.SingleAlly);

        var request = ExecuteAndCaptureRequest(ability, _healer, _covered);

        Assert.IsNull(request.Cover);
    }

    // ---- かばわないとき: かばうキャラ自身が狙われた ----

    // 騎士自身が敵の単体攻撃で狙われたときは、騎士がそのまま受ける
    [Test]
    public void Execute_騎士自身が狙われたときは騎士がそのまま受ける()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _knight);

        Assert.AreSame(_knight, request.Hits[0].TargetDamages.Single().Target);
    }

    // 騎士自身が敵の単体攻撃で狙われたときは、かばう組は null
    [Test]
    public void Execute_騎士自身が狙われたときはかばう組はnull()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _knight);

        Assert.IsNull(request.Cover);
    }

    // ---- かばわないとき: かばうキャラが戦闘不能 ----

    // 騎士が戦闘不能なら、守られた味方がそのまま受ける
    [Test]
    public void Execute_騎士が戦闘不能なら守られた味方がそのまま受ける()
    {
        _knight.SetCurrentHp(0);
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreSame(_covered, request.Hits[0].TargetDamages.Single().Target);
    }

    // 騎士が戦闘不能なら、狙う相手は守られた味方のまま
    [Test]
    public void Execute_騎士が戦闘不能なら狙う相手は守られた味方のまま()
    {
        _knight.SetCurrentHp(0);
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.AreSame(_covered, request.FocusTarget);
    }

    // 騎士が戦闘不能なら、かばう組は null
    [Test]
    public void Execute_騎士が戦闘不能ならかばう組はnull()
    {
        _knight.SetCurrentHp(0);
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _covered);

        Assert.IsNull(request.Cover);
    }

    // ---- かばわないとき: かばうが付いていない ----

    // かばうが付いていない味方が敵の単体攻撃で狙われたときは、その味方がそのまま受ける
    [Test]
    public void Execute_かばうが付いていない味方が狙われたときはその味方がそのまま受ける()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _healer);

        Assert.AreSame(_healer, request.Hits[0].TargetDamages.Single().Target);
    }

    // かばうが付いていない味方が敵の単体攻撃で狙われたときは、かばう組は null
    [Test]
    public void Execute_かばうが付いていない味方が狙われたときはかばう組はnull()
    {
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _healer);

        Assert.IsNull(request.Cover);
    }

    // 騎士が付けたバフでも Category が Cover でないものしか付いていない味方は、かばわれずそのまま受ける(D-187)
    [Test]
    public void Execute_CategoryがCoverでないバフしか無い味方はかばわれない()
    {
        _statusEffectManager.TryApply(_healer.Id, CreateBuff("加速", BuffCategory.Other), _knight);
        var ability = CreateAbility(AbilityTarget.Single);

        var request = ExecuteAndCaptureRequest(ability, _enemy, _healer);

        Assert.AreSame(_healer, request.Hits[0].TargetDamages.Single().Target);
    }

    // ---- helpers ----

    AbilityMotionRequest ExecuteAndCaptureRequest(AbilityDataAsset ability, CharacterStatus user, CharacterStatus selectedTarget)
    {
        AbilityMotionRequest? received = null;
        using var subscription = _abilityMotionState.OnMotionRequested.Subscribe(r => received = r);

        AbilityExecutor.Execute(ability, user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState, selectedTarget);

        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    bool HasEffect(CharacterStatus character, string name) =>
        _statusEffectManager.GetActiveEffects(character.Id).Any(e => e.Name == name);

    AbilityDataAsset CreateAbility(AbilityTarget target, int attackCount = 1) => CreateAbility<AbilityDataAsset>(target, attackCount);

    T CreateAbility<T>(AbilityTarget target, int attackCount) where T : AbilityDataAsset
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.Name = typeof(T).Name;
        asset.Power = AbilityPower;
        asset.AttackCount = attackCount;
        asset.Target = target;
        _created.Add(asset);
        return asset;
    }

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

    DebuffDataAsset CreateDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        _created.Add(asset);
        return asset;
    }

    void CreateContext()
    {
        var coveredAsset = CreatePlayerAsset("Covered");
        var knightAsset = CreatePlayerAsset("Knight");
        var healerAsset = CreatePlayerAsset("Healer");
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "Enemy";
        enemyAsset.Speed = 10f;
        enemyAsset.HP = 100;
        EnsureId(enemyAsset);
        _created.Add(enemyAsset);

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            new List<PlayerDataPositionPair>
            {
                new PlayerDataPositionPair(coveredAsset, 0),
                new PlayerDataPositionPair(knightAsset, 1),
                new PlayerDataPositionPair(healerAsset, 2),
            },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });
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
        _covered = _characters.Single(c => c.Name == "Covered");
        _knight = _characters.Single(c => c.Name == "Knight");
        _healer = _characters.Single(c => c.Name == "Healer");
        _enemy = _characters.Single(c => c.Team == CharacterTeam.Enemy);

        _enemy.Attack = EnemyAttack;
        _covered.Defense = CoveredDefense;
        _knight.Defense = KnightDefense;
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

    // ApplyAdditionalEffectの呼び出し回数と渡された対象を記録するテスト用アビリティ
    class TrackingAbilityDataAsset : AbilityDataAsset
    {
        public int CallCount { get; private set; }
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
            LastTargetIds = targetIds.ToList();
        }
    }
}
