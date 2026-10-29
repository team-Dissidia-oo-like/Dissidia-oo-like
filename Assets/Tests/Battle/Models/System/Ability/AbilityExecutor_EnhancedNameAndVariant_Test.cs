using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// AbilityExecutor.Executeの、発動時の名前(AbilityMotionRequest.AbilityName)と、加護によるアビリティのすり替えを検証する(ticket-265)。
// 仕様(名前): ability.ResolveEnhancedName(context)がnull/空文字でなければその名前、そうでなければability.Name。
//   名前は攻撃回数・モーション名と同じく、TriggeredBuffsを付与する前の状態で決める。
// 仕様(すり替え): 最初にability.ResolveVariant(context)で実際に使うアビリティにすり替え、以降(対象・攻撃回数・威力・属性・
//   モーション・付与するバフ/デバフ・追加効果・名前)はすべてすり替え後のアビリティで決める。名前は上のルールをすり替え後のアビリティに当てはめる。
public class AbilityExecutor_EnhancedNameAndVariant_Test
{
    List<Object> _created;
    StatusEffectManager _statusEffectManager;
    SpecialParameterManager _specialParameterManager;
    TurnOrderCalculator _turnOrderCalculator;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _user;
    List<CharacterStatus> _enemies;
    IReadOnlyList<CharacterStatus> _characters;
    BuffDataAsset _seiryu;
    BuffDataAsset _nureba;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        CreateContext(enemyCount: 2);
        _abilityMotionState = new AbilityMotionState();
        _seiryu = CreateBuff("青龍の加護");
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

    // ---- ① 発動時の名前 ----

    // 変化の仕組みを持たない土台のアビリティは、Nameがそのまま名前になる
    [Test]
    public void Execute_土台のアビリティはNameが名前になる()
    {
        var ability = CreateAbility<AbilityDataAsset>("斬撃");

        var request = ExecuteAndCaptureRequest(ability);

        Assert.AreEqual("斬撃", request.AbilityName);
    }

    // ResolveEnhancedNameが名前を返すアビリティは、その変化後の名前が名前になる
    [Test]
    public void Execute_ResolveEnhancedNameが名前を返すとその名前になる()
    {
        var ability = CreateAbility<FixedEnhancedAbilityDataAsset>("疾風斬り");
        ability.EnhancedNameToReturn = "疾風斬り+";

        var request = ExecuteAndCaptureRequest(ability);

        Assert.AreEqual("疾風斬り+", request.AbilityName);
    }

    // ResolveEnhancedNameが空文字を返すアビリティは、Nameが名前になる(空文字の名前は出さない)
    [Test]
    public void Execute_ResolveEnhancedNameが空文字ならNameが名前になる()
    {
        var ability = CreateAbility<FixedEnhancedAbilityDataAsset>("疾風斬り");
        ability.EnhancedNameToReturn = "";

        var request = ExecuteAndCaptureRequest(ability);

        Assert.AreEqual("疾風斬り", request.AbilityName);
    }

    // ResolveEnhancedNameがnullを返すアビリティは、Nameが名前になる(nullの名前は出さない)
    [Test]
    public void Execute_ResolveEnhancedNameがnullならNameが名前になる()
    {
        var ability = CreateAbility<FixedEnhancedAbilityDataAsset>("疾風斬り");
        ability.EnhancedNameToReturn = null;

        var request = ExecuteAndCaptureRequest(ability);

        Assert.AreEqual("疾風斬り", request.AbilityName);
    }

    // 加護で変化するアビリティを、使用者が使用前から加護をまとった状態で使うと、変化後の名前になる
    [Test]
    public void Execute_使用前から加護をまとっていると変化後の名前になる()
    {
        var ability = CreateShippuGiri();
        _statusEffectManager.TryApply(_user.Id, _seiryu, _user);

        var request = ExecuteAndCaptureRequest(ability);

        Assert.AreEqual("疾風斬り+", request.AbilityName);
    }

    // 加護で変化するアビリティを加護なしで使うと、そのアビリティ自身のTriggeredBuffsで加護が付いても名前は変化前のままになる
    [Test]
    public void Execute_使用時に付与される加護では名前は変化しない()
    {
        var ability = CreateShippuGiri();
        ability.TriggeredBuffs = new[] { _seiryu };

        var request = ExecuteAndCaptureRequest(ability);

        Assert.IsTrue(_statusEffectManager.GetBuffState(_user.Id).HasBuff(_seiryu.Id), "事前条件として使用後に加護が付いていないとこのテストの意味がないため");
        Assert.AreEqual("疾風斬り", request.AbilityName);
    }

    // 名前の判定に使う加護は使用者自身のものであり、敵だけが加護をまとっていても名前は変化しない
    [Test]
    public void Execute_敵だけが加護をまとっていても名前は変化しない()
    {
        var ability = CreateShippuGiri();
        _statusEffectManager.TryApply(_enemies[0].Id, _seiryu, _enemies[0]);

        var request = ExecuteAndCaptureRequest(ability);

        Assert.AreEqual("疾風斬り", request.AbilityName);
    }

    // ---- ② すり替え: 名前 ----

    // 濡烏の加護中に憑依斬を使うと、名前はすり替わり先のName「憑依斬(濡鳥)」になる
    [Test]
    public void Execute_すり替わると名前はすり替わり先のNameになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual("憑依斬(濡鳥)", request.AbilityName);
    }

    // すり替わり先のアビリティ自身が変化後の名前を持つなら、その名前になる(名前のルールをすり替え後のアビリティに当てはめる)
    [Test]
    public void Execute_すり替わり先が変化後の名前を持つとその名前になる()
    {
        var variant = CreateAbility<FixedEnhancedAbilityDataAsset>("憑依斬(濡鳥)");
        variant.EnhancedNameToReturn = "憑依斬(濡鳥)+";
        var hyoizan = CreateVariantAbility("憑依斬", (_nureba, variant));
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual("憑依斬(濡鳥)+", request.AbilityName);
    }

    // すり替わり先のアビリティのResolveEnhancedNameが空なら、すり替わり先のNameになる(すり替わる前のNameには戻らない)
    [Test]
    public void Execute_すり替わり先の変化後の名前が空ならすり替わり先のNameになる()
    {
        var variant = CreateAbility<FixedEnhancedAbilityDataAsset>("憑依斬(濡鳥)");
        variant.EnhancedNameToReturn = "";
        var hyoizan = CreateVariantAbility("憑依斬", (_nureba, variant));
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual("憑依斬(濡鳥)", request.AbilityName);
    }

    // ---- ② すり替え: すり替わり先で決まる内容 ----

    // 攻撃回数(ヒット数)は、すり替わり先のアビリティの攻撃回数になる
    [Test]
    public void Execute_すり替わると攻撃回数はすり替わり先のものになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        hyoizan.AttackCount = 1;
        nurebaVariant.AttackCount = 5;
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual(5, request.Hits.Count);
    }

    // 威力は、すり替わり先のアビリティの威力で計算される
    [Test]
    public void Execute_すり替わると威力はすり替わり先のものになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        hyoizan.Power = 1f;
        nurebaVariant.Power = 30f;
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan, _enemies[0]);

        // 使用者Attack=0・対象Defense=0・耐性なしのため、1発のダメージ = 威力
        Assert.AreEqual(30, request.Hits[0].TargetDamages[0].Damage);
    }

    // 属性は、すり替わり先のアビリティの属性になる
    [Test]
    public void Execute_すり替わると属性はすり替わり先のものになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        hyoizan.Attribute = AttributeType.Fire;
        nurebaVariant.Attribute = AttributeType.Water;
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual(AttributeType.Water, request.Attribute);
    }

    // 属性によるダメージ軽減も、すり替わり先のアビリティの属性で計算される
    [Test]
    public void Execute_すり替わると属性耐性はすり替わり先の属性で計算される()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        hyoizan.Attribute = AttributeType.Fire;
        nurebaVariant.Attribute = AttributeType.Water;
        nurebaVariant.Power = 20f;
        _enemies[0].AttributeResistance = new List<AttributeTypeResistanceEntry> { new() { Type = AttributeType.Water, Value = 0.5f } };
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan, _enemies[0]);

        // 20 × (1 - 0.5) = 10
        Assert.AreEqual(10, request.Hits[0].TargetDamages[0].Damage);
    }

    // 攻撃属性(物理/魔法など)は、すり替わり先のアビリティのものになる
    [Test]
    public void Execute_すり替わると攻撃属性はすり替わり先のものになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        hyoizan.AttackType = AttackType.Melee;
        nurebaVariant.AttackType = AttackType.Magic;
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual(AttackType.Magic, request.AttackType);
    }

    // 再生するモーション(state名)は、すり替わり先のアビリティのものになる
    [Test]
    public void Execute_すり替わるとモーションはすり替わり先のものになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        hyoizan.MotionStateName = "Hyoizan";
        nurebaVariant.MotionStateName = "Hyoizan_Water";
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual("Hyoizan_Water", request.MotionStateName);
    }

    // 対象は、すり替わり先のアビリティの対象設定で決まる(すり替わる前が単体でも、すり替わり先が全体なら敵全員)
    [Test]
    public void Execute_すり替わると対象はすり替わり先の対象設定で決まる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        hyoizan.Target = AbilityTarget.Single;
        nurebaVariant.Target = AbilityTarget.All;
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        CollectionAssert.AreEquivalent(_enemies, request.Hits[0].TargetDamages.Select(d => d.Target).ToList());
    }

    // 使用者に付与するバフは、すり替わり先のアビリティのTriggeredBuffsになる
    [Test]
    public void Execute_すり替わると使用者に付与するバフはすり替わり先のものになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        var variantBuff = CreateBuff("三日月の兜");
        nurebaVariant.TriggeredBuffs = new[] { variantBuff };
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        ExecuteAndCaptureRequest(hyoizan);

        Assert.IsTrue(_statusEffectManager.GetBuffState(_user.Id).HasBuff(variantBuff.Id));
    }

    // すり替わる前のアビリティのTriggeredBuffsは、すり替わったときは付与されない
    [Test]
    public void Execute_すり替わるとすり替わる前のアビリティのバフは付与されない()
    {
        var (hyoizan, _, _) = CreateHyoizan();
        var outerBuff = CreateBuff("加速");
        hyoizan.TriggeredBuffs = new[] { outerBuff };
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        ExecuteAndCaptureRequest(hyoizan);

        Assert.IsFalse(_statusEffectManager.GetBuffState(_user.Id).HasBuff(outerBuff.Id));
    }

    // 対象に付与するデバフは、すり替わり先のアビリティのTriggeredDebuffsになる
    [Test]
    public void Execute_すり替わると対象に付与するデバフはすり替わり先のものになる()
    {
        var (hyoizan, nurebaVariant, _) = CreateHyoizan();
        var variantDebuff = CreateDebuff("濡鳥の怨念");
        nurebaVariant.TriggeredDebuffs = new[] { variantDebuff };
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        ExecuteAndCaptureRequest(hyoizan, _enemies[0]);

        Assert.IsTrue(_statusEffectManager.GetActiveEffects(_enemies[0].Id).Any(e => e.Asset == variantDebuff));
    }

    // すり替わる前のアビリティのTriggeredDebuffsは、すり替わったときは付与されない
    [Test]
    public void Execute_すり替わるとすり替わる前のアビリティのデバフは付与されない()
    {
        var (hyoizan, _, _) = CreateHyoizan();
        var outerDebuff = CreateDebuff("守備力ダウン");
        hyoizan.TriggeredDebuffs = new[] { outerDebuff };
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        ExecuteAndCaptureRequest(hyoizan, _enemies[0]);

        Assert.IsFalse(_statusEffectManager.GetActiveEffects(_enemies[0].Id).Any(e => e.Asset == outerDebuff));
    }

    // 追加効果は、すり替わり先のアビリティのApplyAdditionalEffectになる(モーション要求に入り、発動するとすり替わり先が1回呼ばれる)
    [Test]
    public void Execute_すり替わると追加効果はすり替わり先のものになる()
    {
        var variant = CreateAbility<TrackingAbilityDataAsset>("憑依斬(濡鳥)");
        var hyoizan = CreateVariantAbility("憑依斬", (_nureba, variant));
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        ExecuteAndCaptureRequest(hyoizan);
        _abilityMotionState.NotifyAdditionalEffect();

        Assert.AreEqual(1, variant.CallCount);
    }

    // 追加効果を持つすり替わり先にすり替わったとき、モーション要求には追加効果が入っている
    [Test]
    public void Execute_すり替わり先が追加効果を持つとモーション要求に追加効果が入る()
    {
        var variant = CreateAbility<TrackingAbilityDataAsset>("憑依斬(濡鳥)");
        var hyoizan = CreateVariantAbility("憑依斬", (_nureba, variant));
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.IsNotNull(request.AdditionalEffect);
    }

    // 追加効果を持たないすり替わり先にすり替わったとき、モーション要求には追加効果が入らない
    [Test]
    public void Execute_すり替わり先が追加効果を持たないとモーション要求に追加効果が入らない()
    {
        var (hyoizan, _, _) = CreateHyoizan();
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.IsNull(request.AdditionalEffect);
    }

    // すり替わり先は使用者の加護で選ばれる(青龍の加護中なら青龍の組のアビリティで実行される)
    [Test]
    public void Execute_青龍の加護中は青龍の組のアビリティで実行される()
    {
        var (hyoizan, _, seiryuVariant) = CreateHyoizan();
        seiryuVariant.MotionStateName = "Hyoizan_Wind";
        _statusEffectManager.TryApply(_user.Id, _seiryu, _user);

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual("憑依斬(青龍)", request.AbilityName);
        Assert.AreEqual("Hyoizan_Wind", request.MotionStateName);
    }

    // ResolveVariantには、使用者の状態を表すcontext(Selfが使用者のバフ状態)が渡される
    [Test]
    public void Execute_ResolveVariantには使用者のバフ状態を持つcontextが渡される()
    {
        var variant = CreateAbility<AbilityDataAsset>("すり替わり先");
        var ability = CreateAbility<FixedVariantAbilityDataAsset>("すり替わる前");
        ability.VariantToReturn = variant;
        _statusEffectManager.TryApply(_user.Id, _nureba, _user);

        ExecuteAndCaptureRequest(ability);

        Assert.IsNotNull(ability.LastContext, "ResolveVariantが呼ばれていない");
        Assert.IsTrue(ability.LastContext.Self.HasBuff(_nureba.Id));
    }

    // 上書きしたResolveVariantが返したアビリティで実行される(すり替えがBuffVariantAbilityDataAsset専用の分岐ではなく仮想メソッド経由である)
    [Test]
    public void Execute_上書きしたResolveVariantが返したアビリティで実行される()
    {
        var variant = CreateAbility<AbilityDataAsset>("すり替わり先");
        variant.MotionStateName = "VariantMotion";
        var ability = CreateAbility<FixedVariantAbilityDataAsset>("すり替わる前");
        ability.MotionStateName = "OriginalMotion";
        ability.VariantToReturn = variant;

        var request = ExecuteAndCaptureRequest(ability);

        Assert.AreEqual("すり替わり先", request.AbilityName);
        Assert.AreEqual("VariantMotion", request.MotionStateName);
    }

    // ---- ② すり替え: 当てはまる組が無いとき ----

    // 当てはまる加護が無ければすり替わらず、名前はすり替わる前のName「憑依斬」になる
    [Test]
    public void Execute_加護が無いとすり替わらず名前は元のNameになる()
    {
        var (hyoizan, _, _) = CreateHyoizan();

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual("憑依斬", request.AbilityName);
    }

    // 当てはまる加護が無ければすり替わらず、モーションはすり替わる前のアビリティのものになる
    [Test]
    public void Execute_加護が無いとすり替わらずモーションは元のものになる()
    {
        var (hyoizan, _, _) = CreateHyoizan();
        hyoizan.MotionStateName = "Hyoizan";

        var request = ExecuteAndCaptureRequest(hyoizan);

        Assert.AreEqual("Hyoizan", request.MotionStateName);
    }

    // ---- helpers ----

    AbilityMotionRequest ExecuteAndCaptureRequest(AbilityDataAsset ability, CharacterStatus selectedTarget = null)
    {
        AbilityMotionRequest? received = null;
        using var subscription = _abilityMotionState.OnMotionRequested.Subscribe(r => received = r);

        AbilityExecutor.Execute(
            ability, _user, _characters, _statusEffectManager, _specialParameterManager, _turnOrderCalculator, _abilityMotionState,
            selectedTarget);

        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    T CreateAbility<T>(string name) where T : AbilityDataAsset
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.Name = name;
        asset.Power = 1f;
        asset.AttackCount = 1;
        asset.Target = AbilityTarget.Single;
        asset.MotionStateName = name;
        _created.Add(asset);
        return asset;
    }

    // 青龍の加護中は攻撃回数・stateが変わり、表示名が「疾風斬り+」になる疾風斬り
    BuffConditionalAbilityDataAsset CreateShippuGiri()
    {
        var ability = CreateAbility<BuffConditionalAbilityDataAsset>("疾風斬り");
        ability.Conditions = new List<BuffConditionalAbilityDataAsset.BuffCondition>
        {
            new BuffConditionalAbilityDataAsset.BuffCondition
            {
                RequiredBuff = _seiryu,
                AttackCount = 2,
                MotionStateName = "ShippuGiri_Enhanced",
                EnhancedName = "疾風斬り+",
            },
        };
        return ability;
    }

    // 濡烏の加護→憑依斬(濡鳥)、青龍の加護→憑依斬(青龍)にすり替わる憑依斬
    (BuffVariantAbilityDataAsset hyoizan, AbilityDataAsset nurebaVariant, AbilityDataAsset seiryuVariant) CreateHyoizan()
    {
        var nurebaVariant = CreateAbility<AbilityDataAsset>("憑依斬(濡鳥)");
        var seiryuVariant = CreateAbility<AbilityDataAsset>("憑依斬(青龍)");
        var hyoizan = CreateVariantAbility("憑依斬", (_nureba, nurebaVariant), (_seiryu, seiryuVariant));
        return (hyoizan, nurebaVariant, seiryuVariant);
    }

    BuffVariantAbilityDataAsset CreateVariantAbility(string name, params (BuffDataAsset requiredBuff, AbilityDataAsset ability)[] variants)
    {
        var ability = CreateAbility<BuffVariantAbilityDataAsset>(name);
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
        EnsureEffectId(asset);
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.None;
        EnsureEffectId(asset);
        _created.Add(asset);
        return asset;
    }

    // OnValidateはCreateInstanceでは自動実行されずIdが空のままになる。
    // Idが全部空だと「どのバフでもHasBuffが一致する」状態になりテストが無意味になるため、明示的に採番する
    static void EnsureEffectId(StatusEffectDataAsset asset)
    {
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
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
        _user.SetCurrentHp(100);
        _enemies = _characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        foreach (var enemy in _enemies)
        {
            enemy.SetCurrentHp(100);
        }
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }

    // contextの中身によらず決まった表示名を返す派生アビリティ
    class FixedEnhancedAbilityDataAsset : AbilityDataAsset
    {
        public string EnhancedNameToReturn;

        public override string ResolveEnhancedName(IAbilityContext context) => EnhancedNameToReturn;
    }

    // contextの中身によらず決まったアビリティへすり替わり、渡されたcontextを記録する派生アビリティ
    class FixedVariantAbilityDataAsset : AbilityDataAsset
    {
        public AbilityDataAsset VariantToReturn;
        public IAbilityContext LastContext;

        public override AbilityDataAsset ResolveVariant(IAbilityContext context)
        {
            LastContext = context;
            return VariantToReturn;
        }
    }

    // ApplyAdditionalEffectの呼び出し回数を記録するテスト用アビリティ
    class TrackingAbilityDataAsset : AbilityDataAsset
    {
        public int CallCount { get; private set; }

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            CallCount++;
        }
    }
}
