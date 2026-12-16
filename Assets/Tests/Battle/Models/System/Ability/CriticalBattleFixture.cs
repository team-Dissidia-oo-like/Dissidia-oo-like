using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

// クリティカル(ticket-314)のテストが共有する、実際の戦闘と同じ前提の対戦フィクスチャ。
// 根拠: Spec-Documents(ticket/329、PR #77) システム/アビリティ実行.md「クリティカル」、システム/状態効果/個別効果.md(天性の銃使い)、
//       設計判断/アビリティ実行.md D-212〜D-220、設計判断/状態効果/個別効果.md D-215
// キャラの用意は ReductionBattleFixture(BattleSetupData → BattleMemberManager が作る本物の CharacterStatus。HP1000・攻撃力0・守備力0・耐性なし)に任せ、
// 使用者・対象・付与者が実在し生きていること(Idがあり、一覧にいて、重複しない)は Execute のたびに確かめる。
// 設計書から決めきれず、こう仮定した点(フィクスチャに集めてあるので、実装の名前が違えばここだけ直す):
// - AbilityExecutor.Execute の末尾に IRandomSource を1つ足した形(selectedTarget の次)。設計書は「Execute が IRandomSource を受け取る」としか書いていない
// - CriticalRateBuffDataAsset(BuffDataAssetの派生)は、加算する率を Rate(0〜1。0.4=+40%)、
//   「相手にバフが1つも付いていないときだけ効くか」を OnlyWhenTargetHasNoBuffs で代入できる
// - AbilityHitTargetDamage.IsCritical は bool のフィールド/プロパティ
public class CriticalBattleFixture : IDisposable
{
    // 共通の数値: 使用者の攻撃力20・威力20・対象の守備力0 → クリティカルでない1発は40、クリティカルなら60
    public const float UserAttack = 20f;
    public const float Power = 20f;
    public const int NormalDamage = 40;
    public const int CriticalDamage = 60;

    public ReductionBattleFixture Base { get; }
    public CriticalRollSource Random { get; }

    public StatusEffectManager Manager => Base.Manager;
    public List<CharacterStatus> Players => Base.Players;
    public List<CharacterStatus> Enemies => Base.Enemies;
    public IReadOnlyList<CharacterStatus> Characters => Base.Characters;

    readonly List<UnityEngine.Object> _created = new();

    CriticalBattleFixture(ReductionBattleFixture baseFixture, CriticalRollSource random)
    {
        Base = baseFixture;
        Random = random;
    }

    // rolls: 乱数が引かれる順に返す値(0〜99)。引く回数が rolls を超えたらテストを失敗させる(想定外の乱数の引きを検出するため)
    public static CriticalBattleFixture Create(int playerCount, int enemyCount, params int[] rolls) =>
        new(ReductionBattleFixture.Create(playerCount, enemyCount), new CriticalRollSource(rolls));

    // ---- 効果アセットの作成 ----

    // クリティカル率を rate(0.4 = +40%)だけ上げるバフ。onlyWhenTargetHasNoBuffs が true なら、相手にバフが1つも付いていないときだけ効く
    public CriticalRateBuffDataAsset CreateCriticalRateBuff(string name, float rate, bool onlyWhenTargetHasNoBuffs, int duration = 5)
    {
        var asset = ScriptableObject.CreateInstance<CriticalRateBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        asset.Rate = rate;
        asset.OnlyWhenTargetHasNoBuffs = onlyWhenTargetHasNoBuffs;
        _created.Add(asset);
        return asset;
    }

    // 天性の銃使い: 相手にバフが1つも付いていないとき、クリティカル率+40%(持続5ターン)
    public CriticalRateBuffDataAsset CreateTenseiGunner(string name = "天性の銃使い") => CreateCriticalRateBuff(name, 0.4f, true);

    // かばう(守られる味方に付き、付けたキャラ=Sourceがかばう)
    public BuffDataAsset CreateCoverBuff(string name = "かばう") => Base.CreateBuff(name, BuffCategory.Cover);

    // ---- 操作・確認 ----

    // holder に効果を付ける(付与者は省略すれば holder 自身)
    public void Give(CharacterStatus holder, StatusEffectDataAsset effect, CharacterStatus source = null)
    {
        Base.AssertParticipants(holder);
        Assert.IsTrue(Manager.TryApply(holder.Id, effect, source ?? holder), $"前提: {holder.Name} に {effect.Name} が付かなかった");
    }

    // アビリティを実行して、AbilityMotionStateに渡った要求を返す。乱数は Random を渡す。ヒットの反映(NotifyHit)は呼び出し側が進める
    public AbilityMotionRequest Execute(
        AbilityDataAsset ability, CharacterStatus user, AbilityMotionState state, CharacterStatus selectedTarget = null)
    {
        Base.AssertParticipants(user);
        if (selectedTarget != null)
        {
            Base.AssertParticipants(selectedTarget);
        }

        AbilityMotionRequest? received = null;
        using var subscription = state.OnMotionRequested.Subscribe(r => received = r);
        AbilityExecutor.Execute(
            ability, user, Characters, Manager, Base.SpecialParameterManager, Base.TurnOrderCalculator, state, selectedTarget, Random);
        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return received.Value;
    }

    // そのヒットの、その対象ぶんの内訳(ダメージとIsCritical)
    public static AbilityHitTargetDamage HitOf(AbilityMotionRequest request, int hitIndex, CharacterStatus target) =>
        request.Hits[hitIndex].TargetDamages.Single(d => d.Target == target);

    // 全ヒットの、その対象ぶんのIsCriticalを並べたもの
    public static bool[] CriticalFlags(AbilityMotionRequest request, CharacterStatus target) =>
        request.Hits.Select(h => h.TargetDamages.Single(d => d.Target == target).IsCritical).ToArray();

    // 全ヒットの、その対象ぶんのダメージを並べたもの
    public static int[] Damages(AbilityMotionRequest request, CharacterStatus target) =>
        request.Hits.Select(h => h.TargetDamages.Single(d => d.Target == target).Damage).ToArray();

    // 使用者の攻撃力・アビリティの威力を、共通の数値(1発40)にそろえた単体攻撃
    public AbilityDataAsset CreateSingleAbility(int attackCount = 1) => Base.CreateAbility(AbilityTarget.Single, Power, attackCount);

    public AbilityDataAsset CreateAllAbility(int attackCount = 1) => Base.CreateAbility(AbilityTarget.All, Power, attackCount);

    // 破棄を登録する(テスト内で作ったアセットをTearDownで消すため)
    public T Track<T>(T obj) where T : UnityEngine.Object
    {
        _created.Add(obj);
        return obj;
    }

    public void Dispose()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
        Base.Dispose();
    }
}

// クリティカルの判定に使う乱数。テストが返す値を順番に決める。
// 設計書(D-214): 判定は Next(100) < 率(%) で、率が0%の組は引かない。引く順はヒット→対象の順
public class CriticalRollSource : IRandomSource
{
    readonly Queue<int> _rolls;

    // 引かれた Next の maxExclusive を順に記録したもの
    public List<int> Calls { get; } = new();

    public CriticalRollSource(IEnumerable<int> rolls)
    {
        _rolls = new Queue<int>(rolls);
    }

    // これから引かれる乱数の値を後ろに足す
    public void Enqueue(params int[] rolls)
    {
        foreach (var roll in rolls)
        {
            _rolls.Enqueue(roll);
        }
    }

    // クリティカルの判定はNext(100)だけを使う。NextDoubleが引かれたら判定の仕様が変わったということなので、例外にして気づけるようにする
    public double NextDouble() => throw new NotSupportedException();

    public int Next(int maxExclusive)
    {
        Calls.Add(maxExclusive);
        if (_rolls.Count == 0)
        {
            throw new AssertionException($"想定外の乱数の引き(Next({maxExclusive}) の {Calls.Count} 回目)。率0%の組は引かないはず");
        }
        var value = _rolls.Dequeue();
        Assert.That(value, Is.InRange(0, maxExclusive - 1), "テストが返す乱数の値が範囲外");
        return value;
    }
}
