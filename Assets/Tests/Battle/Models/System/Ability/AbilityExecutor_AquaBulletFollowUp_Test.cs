using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEditor;

// 盗賊のアクアバレットが、天性の銃使い中に攻撃回数3→6(後半の3ヒットが追撃)になり、再生するステートが追撃用に差し替わることの検証。
// 根拠: Spec-Documents(ticket/329、PR #77) システム/アビリティ実行.md「クリティカル」末尾(追撃・名前ポップアップ1回・合計ダメージ1回・最初の3発で倒れても後半が出る)、
//       設計判断/アビリティ実行.md D-218(追撃は2回目の要求ではなく、攻撃回数と再生ステートの差し替え。BuffConditionalAbilityDataAsset)、
//       システム/状態効果/個別効果.md(追撃はアクアバレット側が持つ)
// 実アセット「2-アクアバレット」「天性の銃使い」を読み込んで検証する(アセットの書き換えはしない)。
// 設計書から決めきれず、こう仮定した点:
// - 追撃用ステートの名前は設計書に無いので、「空でなく、通常のステート名(AquaBullet)と違う」ことだけを確かめる
// - 通常時の攻撃回数3・ステート名 AquaBullet は現状のアセットのまま(追撃の条件が外れたときに戻る値)
// 共通の数値: 盗賊の攻撃力20・アクアバレットの威力0・対象の守備力0 → 1発20
public class AbilityExecutor_AquaBulletFollowUp_Test
{
    const string AquaBulletPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Thief/2-アクアバレット.asset";
    const string TenseiPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/天性の銃使い.asset";
    const string NormalStateName = "AquaBullet";
    const int PerHit = 20;

    CriticalBattleFixture _f;
    AbilityMotionState _state;
    CharacterStatus _thief;
    CharacterStatus _target;
    AbilityDataAsset _aquaBullet;
    BuffDataAsset _tensei;

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _state = new AbilityMotionState();
        _thief = _f.Players[0];
        _target = _f.Enemies[0];
        _thief.Attack = 20f;
        _aquaBullet = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(AquaBulletPath);
        _tensei = AssetDatabase.LoadAssetAtPath<BuffDataAsset>(TenseiPath);
        Assert.IsNotNull(_aquaBullet, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(_tensei, "アセットが読み込めないとこのテストの意味がないため");
        _f.Base.AssertParticipants(_thief, _target);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- アセットの設定 ----

    // アクアバレットは、バフの有無で攻撃回数とステートを差し替える BuffConditionalAbilityDataAsset で、天性の銃使いのときの組は 6ヒット・追撃用ステート
    [Test]
    public void アクアバレットは天性の銃使いのとき6ヒットと追撃用ステートに差し替わる設定になっている()
    {
        Assert.IsInstanceOf<BuffConditionalAbilityDataAsset>(_aquaBullet);
        var conditional = (BuffConditionalAbilityDataAsset)_aquaBullet;

        var condition = conditional.Conditions.Single(c => c.RequiredBuff == _tensei);

        Assert.AreEqual(6, condition.AttackCount);
        Assert.IsFalse(string.IsNullOrEmpty(condition.MotionStateName), "追撃用ステートの名前が未設定");
        Assert.AreNotEqual(NormalStateName, condition.MotionStateName, "通常のステートのままではOnHitが3回しか鳴らない");
    }

    // 通常時(天性の銃使いが無いとき)の攻撃回数は3、ステートは AquaBullet のまま
    [Test]
    public void アクアバレットの通常時は3ヒットで通常のステート()
    {
        var context = new AbilityContext(_thief, _f.Characters, _f.Manager, _f.Base.SpecialParameterManager);

        Assert.AreEqual(3, _aquaBullet.CalculateAttackCount(context));
        Assert.AreEqual(NormalStateName, _aquaBullet.ResolveMotionStateName(context));
    }

    // ---- 実行 ----

    // 天性の銃使い中は6ヒットで、再生するステートが追撃用に差し替わる
    [Test]
    public void Execute_天性の銃使い中は6ヒットで追撃用ステートになる()
    {
        _f.Give(_thief, _tensei);
        _f.Random.Enqueue(Enumerable.Repeat(99, 6).ToArray());

        var request = _f.Execute(_aquaBullet, _thief, _state, _target);

        Assert.AreEqual(6, request.Hits.Count);
        Assert.AreNotEqual(NormalStateName, request.MotionStateName);
        Assert.IsFalse(string.IsNullOrEmpty(request.MotionStateName));
    }

    // 天性の銃使いが無ければ3ヒットで通常のステート(追撃は出ない)
    [Test]
    public void Execute_天性の銃使いが無ければ3ヒットで通常のステート()
    {
        var request = _f.Execute(_aquaBullet, _thief, _state, _target);

        Assert.AreEqual(3, request.Hits.Count);
        Assert.AreEqual(NormalStateName, request.MotionStateName);
    }

    // 追撃(後半の3ヒット)も同じ対象への通常の1発で、1ヒット20。バフの無い敵なので6ヒットぶんすべて判定され、乱数を6回引く
    [Test]
    public void Execute_追撃の3ヒットも前半と同じ対象へ同じダメージで判定される()
    {
        _f.Give(_thief, _tensei);
        _f.Random.Enqueue(Enumerable.Repeat(99, 6).ToArray());

        var request = _f.Execute(_aquaBullet, _thief, _state, _target);

        CollectionAssert.AreEqual(Enumerable.Repeat(PerHit, 6), CriticalBattleFixture.Damages(request, _target));
        Assert.IsTrue(request.Hits.All(h => h.TargetDamages.Count == 1 && h.TargetDamages[0].Target == _target));
        Assert.AreEqual(6, _f.Random.Calls.Count);
    }

    // 追撃のヒットもクリティカルになりうる: 6回の判定が [通る, 通らない, 通る, 通らない, 通る, 通らない] なら、後半の3ヒットのうち1・3番目がクリティカル(30)
    [Test]
    public void Execute_追撃のヒットもクリティカルになりうる()
    {
        _f.Give(_thief, _tensei);
        _f.Random.Enqueue(0, 99, 0, 99, 0, 99);

        var request = _f.Execute(_aquaBullet, _thief, _state, _target);

        CollectionAssert.AreEqual(new[] { true, false, true, false, true, false }, CriticalBattleFixture.CriticalFlags(request, _target));
        CollectionAssert.AreEqual(new[] { 30, 20, 30, 20, 30, 20 }, CriticalBattleFixture.Damages(request, _target));
    }

    // 追撃は別の技ではなく同じ1回の実行の続き: モーション要求は1つだけ
    [Test]
    public void Execute_追撃してもモーション要求は1つだけ()
    {
        _f.Give(_thief, _tensei);
        _f.Random.Enqueue(Enumerable.Repeat(99, 6).ToArray());
        var requestCount = 0;
        using var subscription = _state.OnMotionRequested.Subscribe(_ => requestCount++);

        AbilityExecutor.Execute(_aquaBullet, _thief, _f.Characters, _f.Manager, _f.Base.SpecialParameterManager, _f.Base.TurnOrderCalculator, _state, _target, _f.Random);

        Assert.AreEqual(1, requestCount);
    }

    // 合計ダメージも6ヒットぶんを1回で出す(20 × 6 = 120)
    [Test]
    public void NotifyMotionFinished_合計ダメージは6ヒットぶんを1回で出す()
    {
        _f.Give(_thief, _tensei);
        _f.Random.Enqueue(Enumerable.Repeat(99, 6).ToArray());
        _f.Execute(_aquaBullet, _thief, _state, _target);
        var totals = new List<IReadOnlyList<AbilityHitTargetDamage>>();
        using var subscription = _state.OnMotionFinished.Subscribe(totals.Add);

        for (var i = 0; i < 6; i++)
        {
            _state.NotifyHit();
        }
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, totals.Count);
        Assert.AreEqual(PerHit * 6, totals[0].Single(d => d.Target == _target).Damage);
    }

    // 追撃でバフ・デバフは増えない: 実行後、対象には何も付かず、使用者には天性の銃使いだけが残る
    [Test]
    public void Execute_追撃で付与や追加効果は増えない()
    {
        _f.Give(_thief, _tensei);
        _f.Random.Enqueue(Enumerable.Repeat(99, 6).ToArray());

        _f.Execute(_aquaBullet, _thief, _state, _target);

        Assert.IsEmpty(_f.Manager.GetActiveEffects(_target.Id));
        Assert.AreEqual(1, _f.Manager.GetActiveEffects(_thief.Id).Count);
    }

    // 最初の3発で相手が倒れても、後半のヒットは出る(HPは0より下がらない): 対象のHP10で6回NotifyHitしても全ヒットが流れ、HPは0
    [Test]
    public void NotifyHit_最初の3発で倒れても後半のヒットも出る()
    {
        _target.SetCurrentHp(10);
        _f.Give(_thief, _tensei);
        _f.Random.Enqueue(Enumerable.Repeat(99, 6).ToArray());
        _f.Execute(_aquaBullet, _thief, _state, _target);
        var hitCount = 0;
        using var subscription = _state.OnHit.Subscribe(_ => hitCount++);

        for (var i = 0; i < 6; i++)
        {
            _state.NotifyHit();
        }

        Assert.AreEqual(6, hitCount);
        Assert.AreEqual(0, _target.CurrentHp.CurrentValue);
    }
}
