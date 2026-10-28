using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセット「憑依斬（青龍）」「憑依斬（濡鳥）」の使用条件(RequiredBuffs)が仕様どおり設定されていることを検証する。
// 仕様: 憑依斬（青龍）は青龍の加護中だけ、憑依斬（濡鳥）は濡烏の加護中だけ使える。
// アセットの読み込みのみで、書き換えは行わない。
public class SamuraiHyoizanRequiredBuffs_Test
{
    const string HyoizanSeiryuPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Samurai/EX-憑依斬（青龍）.asset";
    const string HyoizanNurebaPath = "Assets/Project/Addressable/BattleData/Abilities/Players/Samurai/EX-憑依斬（濡鳥）.asset";
    const string SeiryuPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/青龍の加護.asset";
    const string NurebaPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/濡烏の加護.asset";

    static AbilityDataAsset LoadAbility(string path) => AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path);
    static BuffDataAsset LoadBuff(string path) => AssetDatabase.LoadAssetAtPath<BuffDataAsset>(path);

    // 憑依斬（青龍）の必要なバフは、青龍の加護ただ1つである
    [Test]
    public void 憑依斬青龍の必要なバフは青龍の加護だけである()
    {
        var ability = LoadAbility(HyoizanSeiryuPath);
        var seiryu = LoadBuff(SeiryuPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(seiryu, "アセットが読み込めないとこのテストの意味がないため");

        CollectionAssert.AreEqual(new[] { seiryu }, ability.RequiredBuffs);
    }

    // 憑依斬（濡鳥）の必要なバフは、濡烏の加護ただ1つである
    [Test]
    public void 憑依斬濡鳥の必要なバフは濡烏の加護だけである()
    {
        var ability = LoadAbility(HyoizanNurebaPath);
        var nureba = LoadBuff(NurebaPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(nureba, "アセットが読み込めないとこのテストの意味がないため");

        CollectionAssert.AreEqual(new[] { nureba }, ability.RequiredBuffs);
    }

    // 実アセット同士の組み合わせで、憑依斬（青龍）は青龍の加護をまとっていれば使え、濡烏の加護だけ・加護なしでは使えない
    [TestCase(SeiryuPath, true)]
    [TestCase(NurebaPath, false)]
    [TestCase(null, false)]
    public void 憑依斬青龍は青龍の加護中だけ使える(string selfBuffPath, bool expected)
    {
        var ability = LoadAbility(HyoizanSeiryuPath);

        Assert.AreEqual(expected, ability.IsUsable(ContextWithBuff(selfBuffPath)));
    }

    // 実アセット同士の組み合わせで、憑依斬（濡鳥）は濡烏の加護をまとっていれば使え、青龍の加護だけ・加護なしでは使えない
    [TestCase(NurebaPath, true)]
    [TestCase(SeiryuPath, false)]
    [TestCase(null, false)]
    public void 憑依斬濡鳥は濡烏の加護中だけ使える(string selfBuffPath, bool expected)
    {
        var ability = LoadAbility(HyoizanNurebaPath);

        Assert.AreEqual(expected, ability.IsUsable(ContextWithBuff(selfBuffPath)));
    }

    static FakeAbilityContext ContextWithBuff(string buffPath)
    {
        var self = buffPath == null ? new FakeBuffState() : new FakeBuffState(LoadBuff(buffPath));
        return new FakeAbilityContext(self);
    }

    class FakeBuffState : ICharacterBuffState
    {
        readonly HashSet<string> _buffIds = new();

        public FakeBuffState(params BuffDataAsset[] buffs)
        {
            foreach (var buff in buffs)
            {
                _buffIds.Add(buff.Id);
            }
        }

        public bool HasBuff(string buffId) => _buffIds.Contains(buffId);
        public bool HasDebuff(string debuffId) => false;
        public int BuffCount => _buffIds.Count;
        public int DebuffCount => 0;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }

    class FakeAbilityContext : IAbilityContext
    {
        public FakeAbilityContext(ICharacterBuffState self)
        {
            Self = self;
        }

        public ICharacterBuffState Self { get; }
        public IReadOnlyList<ICharacterBuffState> Allies { get; } = new List<ICharacterBuffState>();
        public IReadOnlyList<ICharacterBuffState> Enemies { get; } = new List<ICharacterBuffState>();

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
