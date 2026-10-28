using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// BuffVariantAbilityDataAsset(使用者の加護で別のアビリティにすり替わるアビリティ)を検証する(ticket-265)。
// 組の探し方: Variantsを先頭から調べ、使用者(context.Self)がRequiredBuffをまとっている最初の組。
// RequiredBuffまたはAbilityがnullの組は飛ばす。Variantsがnullなら組無し。
// ResolveVariant: 組があればその組のAbility、無ければ自分自身。
// IsUsable: 組があり、かつその組のAbility.IsUsable(context)がtrueのときだけtrue。組が無ければfalse。
// ResolveEnhancedName: 組があればその組のAbility.Name、無ければnull。
// 設定漏れ時の警告ログの有無は実装方針に記載が無いため、ここでは検証しない(Warningはテストを失敗させない)。
public class BuffVariantAbilityDataAsset_Test
{
    List<Object> _created;
    BuffDataAsset _seiryu;
    BuffDataAsset _nureba;
    BuffDataAsset _unrelated;
    AbilityDataAsset _seiryuVariant;
    AbilityDataAsset _nurebaVariant;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _seiryu = CreateBuff("青龍の加護");
        _nureba = CreateBuff("濡烏の加護");
        _unrelated = CreateBuff("加速");
        _seiryuVariant = CreatePlainAbility("憑依斬(青龍)");
        _nurebaVariant = CreatePlainAbility("憑依斬(濡鳥)");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    // ---- 型 ----

    // BuffVariantAbilityDataAssetはAbilityDataAssetの派生である(使用者のAbilitiesにそのまま入れられる)
    [Test]
    public void 型_AbilityDataAssetの派生である()
    {
        Assert.IsTrue(typeof(AbilityDataAsset).IsAssignableFrom(typeof(BuffVariantAbilityDataAsset)));
    }

    // ---- ResolveVariant ----

    // 組のRequiredBuffをまとっていれば、その組のAbilityを返す
    [Test]
    public void ResolveVariant_必要なバフをまとっていると組のアビリティを返す()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.AreSame(_nurebaVariant, ability.ResolveVariant(ContextWithBuffs(_nureba)));
    }

    // 2番目の組だけが当てはまるとき、その組のAbilityを返す(先頭の組だけを見ているわけではない)
    [Test]
    public void ResolveVariant_2番目の組だけが当てはまるとその組のアビリティを返す()
    {
        var ability = CreateVariantAbility(
            Variant(_nureba, _nurebaVariant),
            Variant(_seiryu, _seiryuVariant));

        Assert.AreSame(_seiryuVariant, ability.ResolveVariant(ContextWithBuffs(_seiryu)));
    }

    // 複数の組が同時に当てはまるとき、先頭の組のAbilityを返す
    [Test]
    public void ResolveVariant_複数の組が当てはまると先頭の組のアビリティを返す()
    {
        var ability = CreateVariantAbility(
            Variant(_nureba, _nurebaVariant),
            Variant(_seiryu, _seiryuVariant));

        Assert.AreSame(_nurebaVariant, ability.ResolveVariant(ContextWithBuffs(_seiryu, _nureba)));
    }

    // バフを何もまとっていなければ、当てはまる組が無いので自分自身を返す
    [Test]
    public void ResolveVariant_バフが無いと自分自身を返す()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.AreSame(ability, ability.ResolveVariant(ContextWithBuffs()));
    }

    // 組の条件と関係ないバフだけをまとっていても、当てはまる組が無いので自分自身を返す
    [Test]
    public void ResolveVariant_無関係なバフだけだと自分自身を返す()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.AreSame(ability, ability.ResolveVariant(ContextWithBuffs(_unrelated)));
    }

    // 組が1つも無ければ、バフをまとっていても自分自身を返す
    [Test]
    public void ResolveVariant_組が空なら自分自身を返す()
    {
        var ability = CreateVariantAbility();

        Assert.AreSame(ability, ability.ResolveVariant(ContextWithBuffs(_nureba)));
    }

    // Variantsがnullなら組無しとして扱い、例外を投げずに自分自身を返す
    [Test]
    public void ResolveVariant_Variantsがnullなら自分自身を返す()
    {
        var ability = CreateVariantAbility();
        ability.Variants = null;

        Assert.AreSame(ability, ability.ResolveVariant(ContextWithBuffs(_nureba)));
    }

    // RequiredBuffがnullの組は飛ばされ、後ろの当てはまる組のAbilityを返す
    [Test]
    public void ResolveVariant_RequiredBuffがnullの組は飛ばされ後ろの組のアビリティを返す()
    {
        var ability = CreateVariantAbility(
            Variant(null, _seiryuVariant),
            Variant(_nureba, _nurebaVariant));

        Assert.AreSame(_nurebaVariant, ability.ResolveVariant(ContextWithBuffs(_nureba)));
    }

    // RequiredBuffがnullの組しか無いとき、(バフが1つも無くても)当てはまる扱いにならず自分自身を返す
    [Test]
    public void ResolveVariant_RequiredBuffがnullの組しか無いと自分自身を返す()
    {
        var ability = CreateVariantAbility(Variant(null, _seiryuVariant));

        Assert.AreSame(ability, ability.ResolveVariant(ContextWithBuffs()));
    }

    // Abilityがnullの組は(RequiredBuffをまとっていても)飛ばされ、後ろの当てはまる組のAbilityを返す
    [Test]
    public void ResolveVariant_Abilityがnullの組は飛ばされ後ろの組のアビリティを返す()
    {
        var ability = CreateVariantAbility(
            Variant(_nureba, null),
            Variant(_seiryu, _seiryuVariant));

        Assert.AreSame(_seiryuVariant, ability.ResolveVariant(ContextWithBuffs(_nureba, _seiryu)));
    }

    // RequiredBuffをまとっていても、その組のAbilityがnullで他に当てはまる組が無ければ自分自身を返す(nullを返さない)
    [Test]
    public void ResolveVariant_当てはまる組のAbilityがnullしか無いと自分自身を返す()
    {
        var ability = CreateVariantAbility(Variant(_nureba, null));

        Assert.AreSame(ability, ability.ResolveVariant(ContextWithBuffs(_nureba)));
    }

    // 判定対象は使用者自身(Self)のバフであり、味方・敵だけがそのバフをまとっていても自分自身を返す
    [Test]
    public void ResolveVariant_味方や敵だけがバフをまとっていても自分自身を返す()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));
        var context = new FakeAbilityContext(
            self: new FakeBuffState(),
            allies: new[] { new FakeBuffState(_nureba) },
            enemies: new[] { new FakeBuffState(_nureba) });

        Assert.AreSame(ability, ability.ResolveVariant(context));
    }

    // ---- IsUsable ----

    // 当てはまる組があり、その組のAbilityが使えるならtrue
    [Test]
    public void IsUsable_当てはまる組のアビリティが使えるならtrue()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.IsTrue(ability.IsUsable(ContextWithBuffs(_nureba)));
    }

    // 当てはまる組があっても、その組のAbilityが使えない(必要なバフが足りない)ならfalse
    [Test]
    public void IsUsable_当てはまる組のアビリティが使えないならfalse()
    {
        _nurebaVariant.RequiredBuffs = new[] { _unrelated };
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_nureba)));
    }

    // 当てはまる組が無ければ、自分自身のRequiredBuffsが空(土台なら常に使える状態)でもfalse
    [Test]
    public void IsUsable_当てはまる組が無ければfalse()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs()));
    }

    // Variantsがnullなら組無しとしてfalse(例外を投げない)
    [Test]
    public void IsUsable_Variantsがnullならfalse()
    {
        var ability = CreateVariantAbility();
        ability.Variants = null;

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_nureba)));
    }

    // 組が空ならfalse
    [Test]
    public void IsUsable_組が空ならfalse()
    {
        var ability = CreateVariantAbility();

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_nureba)));
    }

    // RequiredBuffをまとっていても、その組のAbilityがnullで他に当てはまる組が無ければfalse
    [Test]
    public void IsUsable_当てはまる組のAbilityがnullしか無いとfalse()
    {
        var ability = CreateVariantAbility(Variant(_nureba, null));

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_nureba)));
    }

    // 使えるかどうかは、先頭の当てはまる組のAbilityで決まる(後ろの組のAbilityが使えても、先頭の組が使えなければfalse)
    [Test]
    public void IsUsable_先頭の当てはまる組のアビリティが使えなければ後ろの組が使えてもfalse()
    {
        _nurebaVariant.RequiredBuffs = new[] { _unrelated };
        var ability = CreateVariantAbility(
            Variant(_nureba, _nurebaVariant),
            Variant(_seiryu, _seiryuVariant));

        Assert.IsFalse(ability.IsUsable(ContextWithBuffs(_nureba, _seiryu)));
    }

    // 組のAbility.IsUsableには、BuffVariantAbilityDataAsset.IsUsableに渡したcontextがそのまま渡される
    [Test]
    public void IsUsable_組のアビリティのIsUsableに同じcontextが渡される()
    {
        var tracking = ScriptableObject.CreateInstance<UsableTrackingAbilityDataAsset>();
        tracking.Name = "記録用";
        _created.Add(tracking);
        var ability = CreateVariantAbility(Variant(_nureba, tracking));
        var context = ContextWithBuffs(_nureba);

        ability.IsUsable(context);

        Assert.AreSame(context, tracking.LastContext);
    }

    // ---- ResolveEnhancedName ----

    // 当てはまる組があれば、その組のAbilityのNameを返す
    [Test]
    public void ResolveEnhancedName_当てはまる組のアビリティのNameを返す()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.AreEqual("憑依斬(濡鳥)", ability.ResolveEnhancedName(ContextWithBuffs(_nureba)));
    }

    // 複数の組が同時に当てはまるとき、先頭の組のAbilityのNameを返す
    [Test]
    public void ResolveEnhancedName_複数の組が当てはまると先頭の組のアビリティのNameを返す()
    {
        var ability = CreateVariantAbility(
            Variant(_nureba, _nurebaVariant),
            Variant(_seiryu, _seiryuVariant));

        Assert.AreEqual("憑依斬(濡鳥)", ability.ResolveEnhancedName(ContextWithBuffs(_seiryu, _nureba)));
    }

    // 当てはまる組が無ければnull(変化なし)を返す
    [Test]
    public void ResolveEnhancedName_当てはまる組が無ければnullを返す()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs()));
    }

    // 当てはまる組が無いとき、自分自身のNameを返さない(変化なしはnullで表す)
    [Test]
    public void ResolveEnhancedName_当てはまる組が無いとき自分自身のNameを返さない()
    {
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.AreNotEqual(ability.Name, ability.ResolveEnhancedName(ContextWithBuffs()));
    }

    // Variantsがnullならnullを返す(例外を投げない)
    [Test]
    public void ResolveEnhancedName_Variantsがnullならnullを返す()
    {
        var ability = CreateVariantAbility();
        ability.Variants = null;

        Assert.IsNull(ability.ResolveEnhancedName(ContextWithBuffs(_nureba)));
    }

    // Abilityがnullの組は飛ばされ、後ろの当てはまる組のAbilityのNameを返す
    [Test]
    public void ResolveEnhancedName_Abilityがnullの組は飛ばされ後ろの組のNameを返す()
    {
        var ability = CreateVariantAbility(
            Variant(_nureba, null),
            Variant(_seiryu, _seiryuVariant));

        Assert.AreEqual("憑依斬(青龍)", ability.ResolveEnhancedName(ContextWithBuffs(_nureba, _seiryu)));
    }

    // 当てはまる組のAbilityが使えない状態でも、すり替わり先の名前は返す(名前と使用可否は別に決まる)
    [Test]
    public void ResolveEnhancedName_当てはまる組のアビリティが使えなくてもそのNameを返す()
    {
        _nurebaVariant.RequiredBuffs = new[] { _unrelated };
        var ability = CreateVariantAbility(Variant(_nureba, _nurebaVariant));

        Assert.AreEqual("憑依斬(濡鳥)", ability.ResolveEnhancedName(ContextWithBuffs(_nureba)));
    }

    // ---- helpers ----

    BuffVariantAbilityDataAsset CreateVariantAbility(params BuffVariantAbilityDataAsset.Variant[] variants)
    {
        var ability = ScriptableObject.CreateInstance<BuffVariantAbilityDataAsset>();
        ability.Name = "憑依斬";
        ability.AttackCount = 1;
        ability.MotionStateName = "Hyoizan";
        ability.Variants = new List<BuffVariantAbilityDataAsset.Variant>(variants);
        _created.Add(ability);
        return ability;
    }

    static BuffVariantAbilityDataAsset.Variant Variant(BuffDataAsset requiredBuff, AbilityDataAsset ability) =>
        new BuffVariantAbilityDataAsset.Variant
        {
            RequiredBuff = requiredBuff,
            Ability = ability,
        };

    AbilityDataAsset CreatePlainAbility(string name)
    {
        var ability = ScriptableObject.CreateInstance<AbilityDataAsset>();
        ability.Name = name;
        ability.AttackCount = 5;
        ability.MotionStateName = name;
        _created.Add(ability);
        return ability;
    }

    BuffDataAsset CreateBuff(string name)
    {
        var buff = ScriptableObject.CreateInstance<BuffDataAsset>();
        buff.Name = name;
        // OnValidateはCreateInstanceでは自動実行されずIdが空のままになる。
        // Idが全部空だと「どのバフでもHasBuffが一致する」状態になりテストが無意味になるため、明示的に採番する
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(buff, null);
        _created.Add(buff);
        return buff;
    }

    static FakeAbilityContext ContextWithBuffs(params BuffDataAsset[] selfBuffs) =>
        new FakeAbilityContext(new FakeBuffState(selfBuffs), new FakeBuffState[0], new FakeBuffState[0]);

    // IsUsableに渡されたcontextを記録する(常に使える)アビリティ
    class UsableTrackingAbilityDataAsset : AbilityDataAsset
    {
        public IAbilityContext LastContext;

        public override bool IsUsable(IAbilityContext context)
        {
            LastContext = context;
            return true;
        }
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
        public FakeAbilityContext(ICharacterBuffState self, IReadOnlyList<ICharacterBuffState> allies, IReadOnlyList<ICharacterBuffState> enemies)
        {
            Self = self;
            Allies = allies;
            Enemies = enemies;
        }

        public ICharacterBuffState Self { get; }
        public IReadOnlyList<ICharacterBuffState> Allies { get; }
        public IReadOnlyList<ICharacterBuffState> Enemies { get; }

        public int GetSelfSpecialParameterValue(SpecialParameterDataAsset parameter) => 0;
        public int GetSelfCurrentHp() => 0;
        // 無制限(回数制限なし)として扱う。IAbilityContext に GetSelfRemainingUses が増えても既存テストがコンパイルエラーにならないようにする余分なメソッド
        public int? GetSelfRemainingUses(AbilityDataAsset ability) => null;
    }
}
