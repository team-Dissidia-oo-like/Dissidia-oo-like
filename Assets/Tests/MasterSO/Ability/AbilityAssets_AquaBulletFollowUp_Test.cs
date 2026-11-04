using NUnit.Framework;
using UnityEditor;

// 実アセット「2-アクアバレット」が、天性の銃使い中にもう一度発動する(追撃する)設定になっていることの検証(ticket-387)。
// 根拠: Spec-Documents システム/アビリティ実行.md「バフによる追撃（もう一度発動）」(2回目も同じ3ヒット・同じモーション。パネルは裏返らず、名前は2回とも「2-アクアバレット」)・
//       登場クラス表(FollowUpAbilityDataAsset。攻撃回数・ステート名・表示名は変えない)、
//       設計判断/アビリティ実行.md D-256(アクアバレットを FollowUpAbilityDataAsset にし、RequiredBuff は天性の銃使い。2回目も通常の AquaBullet(3ヒット)。D-218を覆す)
// 実アセットを読み込んで検証する(アセットの書き換えはしない)。
// 設計書から決めきれず、こう仮定した点:
// - アセットのパスは現状のまま(Players/Thief/2-アクアバレット.asset・SilverEffects/天性の銃使い.asset)
// - RequiredBuff は public フィールド
public class AbilityAssets_AquaBulletFollowUp_Test
{
    const string AquaBulletPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Thief/2-アクアバレット.asset";
    const string TenseiPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/天性の銃使い.asset";

    ReductionBattleFixture _f;
    CharacterStatus _thief;
    AbilityDataAsset _aquaBullet;
    BuffDataAsset _tensei;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _thief = _f.Players[0];
        _aquaBullet = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(AquaBulletPath);
        _tensei = AssetDatabase.LoadAssetAtPath<BuffDataAsset>(TenseiPath);
        Assert.IsNotNull(_aquaBullet, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(_tensei, "アセットが読み込めないとこのテストの意味がないため");
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- アセットの設定 ----

    // アクアバレットは FollowUpAbilityDataAsset で、追撃に必要なバフ(RequiredBuff)は天性の銃使い
    [Test]
    public void アクアバレットはFollowUpAbilityDataAssetでRequiredBuffが天性の銃使い()
    {
        Assert.IsInstanceOf<FollowUpAbilityDataAsset>(_aquaBullet);

        Assert.AreSame(_tensei, ((FollowUpAbilityDataAsset)_aquaBullet).RequiredBuff);
    }

    // 名前は「2-アクアバレット」(追撃の2回目も同じ名前で出る)
    [Test]
    public void アクアバレットの名前は2_アクアバレット()
    {
        Assert.AreEqual("2-アクアバレット", _aquaBullet.Name);
    }

    // ---- 使用者の状態による判定 ----

    // 天性の銃使い中は追撃する(HasFollowUpがtrue)
    [Test]
    public void HasFollowUp_天性の銃使い中はtrue()
    {
        GiveTensei();

        Assert.IsTrue(_aquaBullet.HasFollowUp(Context()));
    }

    // 天性の銃使いが無ければ追撃しない(HasFollowUpがfalse)
    [Test]
    public void HasFollowUp_天性の銃使いが無ければfalse()
    {
        Assert.IsFalse(_aquaBullet.HasFollowUp(Context()));
    }

    // 天性の銃使い中も攻撃回数は3のまま(D-218の6ヒットではない。追撃は2回目の発動で出す)
    [Test]
    public void CalculateAttackCount_天性の銃使い中も3ヒット()
    {
        GiveTensei();

        Assert.AreEqual(3, _aquaBullet.CalculateAttackCount(Context()));
    }

    // 天性の銃使い中も再生するステートは通常の AquaBullet のまま(追撃用のステートは使わない)
    [Test]
    public void ResolveMotionStateName_天性の銃使い中も通常のAquaBullet()
    {
        GiveTensei();

        Assert.AreEqual("AquaBullet", _aquaBullet.ResolveMotionStateName(Context()));
    }

    // 天性の銃使い中も変化後の表示名は無い(「2-アクアバレット+」は使わず、パネルは裏返らない)
    [Test]
    public void ResolveEnhancedName_天性の銃使い中も変化後の表示名は無い()
    {
        GiveTensei();

        Assert.IsNull(_aquaBullet.ResolveEnhancedName(Context()));
    }

    // ---- 部品 ----

    AbilityContext Context() => new AbilityContext(_thief, _f.Characters, _f.Manager, _f.SpecialParameterManager);

    void GiveTensei()
    {
        _f.AssertParticipants(_thief);
        Assert.IsTrue(_f.Manager.TryApply(_thief.Id, _tensei, _thief), "前提: 天性の銃使いが付かなかった");
    }
}
