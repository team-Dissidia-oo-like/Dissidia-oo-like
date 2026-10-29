using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;
using Object = UnityEngine.Object;

// 反撃の構えのカウンターのテストが共有する部品。
// 根拠: Spec-Documents(ticket/333、PR #79) システム/アビリティ実行.md「反撃（カウンター）」、システム/状態効果/個別効果.md、
//       設計判断/アビリティ実行.md D-227〜D-232、設計判断/状態効果/個別効果.md D-233
// 設計書から決めきれず、こう仮定した点(実装とずれたらここだけ直せば済むよう、仮定はこのファイルに集める):
// - 反撃の構えは CounterStanceBuffDataAsset(DamageReductionBuffDataAsset の派生)で、反撃のアビリティ(AbilityDataAsset)を指す欄を1つ持つ。
//   欄の名前は設計書に無いので、「AbilityDataAsset 型の public インスタンスフィールド」をリフレクションで1つ探して代入する
// - AbilityExecutor.Execute は AbilityReservations を返し、その Counters が CounterReservation の列(Counterer・Attacker・Ability)
// - AbilityExecutor.ExecuteCounter の引数は Execute の「アビリティ・使用者・キャラ一覧・各Manager・AbilityMotionState」に揃え、
//   アビリティの次に「反撃する側・攻撃者」を取る(選ばれた対象・すり替え・予約はそもそも無い)
// - 反撃のアビリティは 名前=反撃・威力0・攻撃回数1・近接物理・無属性・対象Single・ステート KaitenGiri(D-233、仕様の「反撃の中身」)
public class CounterBattleFixture : IDisposable
{
    public const string CounterName = "反撃";
    public const string CounterStateName = "KaitenGiri";

    public ReductionBattleFixture Inner { get; }
    public CounterAssets Assets { get; } = new CounterAssets();

    CounterBattleFixture(ReductionBattleFixture inner)
    {
        Inner = inner;
    }

    public static CounterBattleFixture Create(int playerCount, int enemyCount) =>
        new CounterBattleFixture(ReductionBattleFixture.Create(playerCount, enemyCount));

    public StatusEffectManager Manager => Inner.Manager;
    public List<CharacterStatus> Players => Inner.Players;
    public List<CharacterStatus> Enemies => Inner.Enemies;

    // ownerに反撃の構えを付ける(兜割りと同じく、付けたキャラ=本人)
    public CounterStanceBuffDataAsset GiveCounterStance(CharacterStatus owner, AbilityDataAsset counterAbility = null)
    {
        Inner.AssertParticipants(owner);
        var stance = Assets.CreateCounterStance(counterAbility ?? Assets.CreateCounterAbility());
        Assert.IsTrue(Manager.TryApply(owner.Id, stance, owner), "前提: 反撃の構えが付かなかった");
        return stance;
    }

    // かばう: coveredにかばうを付け、付けた騎士(coverer)がかばう
    public BuffDataAsset GiveCover(CharacterStatus covered, CharacterStatus coverer)
    {
        Inner.AssertParticipants(covered, coverer);
        var cover = Inner.CreateBuff("かばう", BuffCategory.Cover);
        Assert.IsTrue(Manager.TryApply(covered.Id, cover, coverer), "前提: かばうが付かなかった");
        return cover;
    }

    // アビリティを実行して、戻り値の予約と、AbilityMotionStateに渡った要求を返す。ヒットの反映(NotifyHit)は呼び出し側が進める
    public (AbilityReservations Reservations, AbilityMotionRequest Request) Execute(
        AbilityDataAsset ability, CharacterStatus user, AbilityMotionState state, CharacterStatus selectedTarget = null)
    {
        Inner.AssertParticipants(user);
        if (selectedTarget != null)
        {
            Inner.AssertParticipants(selectedTarget);
        }

        AbilityMotionRequest? received = null;
        using var subscription = state.OnMotionRequested.Subscribe(r => received = r);
        var reservations = AbilityExecutor.Execute(
            ability, user, Inner.Characters, Manager, Inner.SpecialParameterManager, Inner.TurnOrderCalculator, state, selectedTarget);
        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return (reservations, received.Value);
    }

    // 反撃を実行して、AbilityMotionStateに渡った要求を返す
    public AbilityMotionRequest ExecuteCounter(
        AbilityDataAsset counterAbility, CharacterStatus counterer, CharacterStatus attacker, AbilityMotionState state, IRandomSource random = null)
    {
        Inner.AssertParticipants(counterer, attacker);

        AbilityMotionRequest? received = null;
        using var subscription = state.OnMotionRequested.Subscribe(r => received = r);
        AbilityExecutor.ExecuteCounter(
            counterAbility, counterer, attacker, Inner.Characters, Manager, Inner.SpecialParameterManager, Inner.TurnOrderCalculator, state, random);
        Assert.IsTrue(received.HasValue, "ExecuteCounterでRequestMotionが呼ばれていない");
        return received.Value;
    }

    public AbilityDataAsset CreateAttack(AbilityTarget target, float power = 10f, int attackCount = 1) =>
        Inner.CreateAbility(target, power, attackCount);

    public void Dispose()
    {
        Assets.Dispose();
        Inner.Dispose();
    }
}

// 反撃の構え・反撃のアビリティのアセットを作り、後始末する(BattleLoopのテストなど、ReductionBattleFixtureを使わない場面でも使う)
public class CounterAssets : IDisposable
{
    // 反撃の構えが「反撃のアビリティ」を指す欄。名前は設計書に無いので、AbilityDataAsset型の public フィールドを探す
    static readonly FieldInfo CounterAbilityField = typeof(CounterStanceBuffDataAsset)
        .GetFields(BindingFlags.Public | BindingFlags.Instance)
        .Single(f => f.FieldType == typeof(AbilityDataAsset));

    readonly List<Object> _created = new();

    public AbilityDataAsset CreateCounterAbility()
    {
        var asset = ScriptableObject.CreateInstance<AbilityDataAsset>();
        asset.Name = CounterBattleFixture.CounterName;
        asset.Power = 0f;
        asset.AttackCount = 1;
        asset.AttackType = AttackType.Melee;
        asset.Attribute = AttributeType.None;
        asset.Target = AbilityTarget.Single;
        asset.MotionStateName = CounterBattleFixture.CounterStateName;
        _created.Add(asset);
        return asset;
    }

    // 反撃の構え: 受けるダメージを常に5%軽減する(解除されない・持続5ターン)+ 攻撃を受けたらcounterAbilityで反撃する
    public CounterStanceBuffDataAsset CreateCounterStance(AbilityDataAsset counterAbility, string name = "反撃の構え")
    {
        var asset = ScriptableObject.CreateInstance<CounterStanceBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 5;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.Rate = 0.05f;
        asset.ConsumedByHit = false;
        CounterAbilityField.SetValue(asset, counterAbility);
        _created.Add(asset);
        return asset;
    }

    public static AbilityDataAsset GetCounterAbility(CounterStanceBuffDataAsset stance) =>
        (AbilityDataAsset)CounterAbilityField.GetValue(stance);

    public T Track<T>(T asset) where T : Object
    {
        _created.Add(asset);
        return asset;
    }

    public void Dispose()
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
}
