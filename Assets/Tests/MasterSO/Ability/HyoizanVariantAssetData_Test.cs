using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセット「EX-憑依斬」(加護ですり替わる憑依斬)と、サムライのアビリティ構成が仕様どおりであることを検証する(ticket-265)。
// 仕様: EX-憑依斬.assetはBuffVariantAbilityDataAsset、Name=「憑依斬」。Variants: 濡烏の加護→EX-憑依斬（濡鳥）、青龍の加護→EX-憑依斬（青龍）。
// PlayerData.asset(サムライ)のAbilitiesはEX-憑依斬（濡鳥）・（青龍）を外してEX-憑依斬を1つ入れた、疾風斬り・水刃・憑依斬の3つ。
// EX-憑依斬.assetの置き場所は、既存の憑依斬（濡鳥）・（青龍）と同じSamuraiフォルダとして扱う。
// アセットの読み込みのみで、書き換えは行わない。
public class HyoizanVariantAssetData_Test
{
    const string SamuraiDir = "Assets/Project/Addressable/BattleData/Abilities/Players/Samurai/";
    const string HyoizanPath = SamuraiDir + "EX-憑依斬.asset";
    const string HyoizanSeiryuPath = SamuraiDir + "EX-憑依斬（青龍）.asset";
    const string HyoizanNurebaPath = SamuraiDir + "EX-憑依斬（濡鳥）.asset";
    const string ShippuGiriPath = SamuraiDir + "1-疾風斬り.asset";
    const string SuijinPath = SamuraiDir + "2-水刃.asset";
    const string SamuraiPlayerDataPath = "Assets/Project/Addressable/CharacterData/Player/PlayerData.asset";
    const string SeiryuPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/青龍の加護.asset";
    const string NurebaPath = "Assets/Project/Addressable/BattleData/Effects/Positive/SilverEffects/濡烏の加護.asset";

    static AbilityDataAsset LoadAbility(string path) => AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path);
    static BuffDataAsset LoadBuff(string path) => AssetDatabase.LoadAssetAtPath<BuffDataAsset>(path);

    static BuffVariantAbilityDataAsset LoadHyoizan()
    {
        var ability = AssetDatabase.LoadAssetAtPath<BuffVariantAbilityDataAsset>(HyoizanPath);
        Assert.IsNotNull(ability, "アセットが読み込めない(またはBuffVariantAbilityDataAssetでない)とこのテストの意味がないため");
        return ability;
    }

    // ---- EX-憑依斬.asset ----

    // EX-憑依斬.assetは、加護ですり替わるアビリティ(BuffVariantAbilityDataAsset)として存在する
    [Test]
    public void EX憑依斬はBuffVariantAbilityDataAssetである()
    {
        var ability = LoadAbility(HyoizanPath);
        Assert.IsNotNull(ability, "アセットが読み込めないとこのテストの意味がないため");

        Assert.IsInstanceOf<BuffVariantAbilityDataAsset>(ability);
    }

    // EX-憑依斬の表示名(Name)は「憑依斬」である
    [Test]
    public void EX憑依斬のNameは憑依斬である()
    {
        Assert.AreEqual("憑依斬", LoadHyoizan().Name);
    }

    // EX-憑依斬には説明文が設定されている(空ではない)
    [Test]
    public void EX憑依斬には説明文が設定されている()
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(LoadHyoizan().Description));
    }

    // EX-憑依斬のVariantsは2組で、先頭が濡烏の加護→EX-憑依斬（濡鳥）、2番目が青龍の加護→EX-憑依斬（青龍）である
    [Test]
    public void EX憑依斬のVariantsは濡烏と青龍の2組である()
    {
        var ability = LoadHyoizan();
        var nureba = LoadBuff(NurebaPath);
        var seiryu = LoadBuff(SeiryuPath);
        var nurebaVariant = LoadAbility(HyoizanNurebaPath);
        var seiryuVariant = LoadAbility(HyoizanSeiryuPath);
        Assert.IsNotNull(nureba, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(seiryu, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(nurebaVariant, "アセットが読み込めないとこのテストの意味がないため");
        Assert.IsNotNull(seiryuVariant, "アセットが読み込めないとこのテストの意味がないため");

        Assert.IsNotNull(ability.Variants);
        Assert.AreEqual(2, ability.Variants.Count);
        Assert.AreSame(nureba, ability.Variants[0].RequiredBuff);
        Assert.AreSame(nurebaVariant, ability.Variants[0].Ability);
        Assert.AreSame(seiryu, ability.Variants[1].RequiredBuff);
        Assert.AreSame(seiryuVariant, ability.Variants[1].Ability);
    }

    // 実アセット同士の組み合わせで、濡烏の加護中はEX-憑依斬（濡鳥）、青龍の加護中はEX-憑依斬（青龍）にすり替わり、加護なしではすり替わらない
    [TestCase(NurebaPath, HyoizanNurebaPath)]
    [TestCase(SeiryuPath, HyoizanSeiryuPath)]
    [TestCase(null, HyoizanPath)]
    public void EX憑依斬は加護に応じたアビリティにすり替わる(string selfBuffPath, string expectedAbilityPath)
    {
        var ability = LoadHyoizan();

        Assert.AreSame(LoadAbility(expectedAbilityPath), ability.ResolveVariant(ContextWithBuffs(selfBuffPath)));
    }

    // 実アセット同士の組み合わせで、変化後の表示名は濡烏の加護中「憑依斬(濡鳥)」、青龍の加護中「憑依斬(青龍)」、加護なしでは変化なし(null)
    [TestCase(NurebaPath, "憑依斬(濡鳥)")]
    [TestCase(SeiryuPath, "憑依斬(青龍)")]
    [TestCase(null, null)]
    public void EX憑依斬の変化後の表示名は加護に応じたすり替わり先の名前になる(string selfBuffPath, string expected)
    {
        var ability = LoadHyoizan();

        Assert.AreEqual(expected, ability.ResolveEnhancedName(ContextWithBuffs(selfBuffPath)));
    }

    // 実アセット同士の組み合わせで、EX-憑依斬は濡烏・青龍どちらかの加護中は使え、加護なしでは使えない
    [TestCase(NurebaPath, true)]
    [TestCase(SeiryuPath, true)]
    [TestCase(null, false)]
    public void EX憑依斬は濡烏か青龍の加護中だけ使える(string selfBuffPath, bool expected)
    {
        var ability = LoadHyoizan();

        Assert.AreEqual(expected, ability.IsUsable(ContextWithBuffs(selfBuffPath)));
    }

    // ---- PlayerData.asset(サムライ) ----

    // サムライのAbilitiesは3つである
    [Test]
    public void サムライのアビリティは3つである()
    {
        Assert.AreEqual(3, LoadSamurai().Abilities.Count);
    }

    // サムライのAbilitiesは、疾風斬り・水刃・EX-憑依斬で構成される(並び順はここでは問わない)
    [Test]
    public void サムライのアビリティは疾風斬りと水刃と憑依斬である()
    {
        var expected = new[] { LoadAbility(ShippuGiriPath), LoadAbility(SuijinPath), LoadAbility(HyoizanPath) };
        Assert.IsTrue(expected.All(a => a != null), "アセットが読み込めないとこのテストの意味がないため");

        CollectionAssert.AreEquivalent(expected, LoadSamurai().Abilities);
    }

    // サムライのAbilitiesには、すり替わり先のEX-憑依斬（濡鳥）・（青龍）が直接入っていない
    [TestCase(HyoizanNurebaPath)]
    [TestCase(HyoizanSeiryuPath)]
    public void サムライのアビリティにすり替わり先の憑依斬は直接入っていない(string variantPath)
    {
        var variant = LoadAbility(variantPath);
        Assert.IsNotNull(variant, "アセットが読み込めないとこのテストの意味がないため");

        CollectionAssert.DoesNotContain(LoadSamurai().Abilities, variant);
    }

    static PlayerDataAsset LoadSamurai()
    {
        var samurai = AssetDatabase.LoadAssetAtPath<PlayerDataAsset>(SamuraiPlayerDataPath);
        Assert.IsNotNull(samurai, "アセットが読み込めないとこのテストの意味がないため");
        Assert.AreEqual("サムライ", samurai.Name, "事前条件としてPlayerData.assetがサムライでないとこのテストの意味がないため");
        return samurai;
    }

    static FakeAbilityContext ContextWithBuffs(string buffPath)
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
