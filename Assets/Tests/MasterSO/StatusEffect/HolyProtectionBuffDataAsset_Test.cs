using NUnit.Framework;

// 聖なる護り(HolyProtectionBuffDataAsset)の守備力・属性耐性の増減を、StatusEffectManagerを通した付与・解除で検証する。
// 根拠: Spec-Documents(ticket/320、PR #73) システム/状態効果/個別効果.md(聖なる護り: 守備力+20・全属性耐性+0.1・持続2ターン、
//       「全属性」は無・火・水・雷・風・地・光・闇のうち無を除く7つ、耐性は小数第4位で丸める、付与前から負の耐性を持つキャラ)、
//       設計判断/状態効果/個別効果.md D-195(耐性は属性ごとのエントリのリストに加減算)・D-200(守備・耐性・デバフ無効を1アセットにまとめる)
// 設計書から決めきれず、こう仮定した点:
// - 聖なる護りは HolyProtectionBuffDataAsset(BuffDataAssetの派生)で、守備力+20・耐性+0.1は固定値(Inspectorで変えるフィールドは仮定しない)。持続ターンは呼び出し側が代入する
// - 耐性の読み取りは CharacterStatus.GetAttributeResistance(AttributeType) を使う(エントリが無い属性は0)
// - 「小数第4位で丸める」は、付与→解除で元の値にきっちり戻ること(浮動小数点の誤差が残らないこと)で検証する。
//   0.2f・0.45f・0.05f は 0.1f を足して引くと素のfloat計算では元に戻らない値
public class HolyProtectionBuffDataAsset_Test
{
    static readonly AttributeType[] AllAttributes =
    {
        AttributeType.Fire, AttributeType.Water, AttributeType.Thunder, AttributeType.Wind,
        AttributeType.Earth, AttributeType.Light, AttributeType.Dark,
    };

    ReductionBattleFixture _f;
    CharacterStatus _target;
    CharacterStatus _giver; // 護りを付けた味方(付与者)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _target = _f.Players[0];
        _giver = _f.Players[1];
        _f.AssertParticipants(_target, _giver);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 守備力 ----

    // 付与されると、対象の守備力が20上がる
    [Test]
    public void OnApplied_守備力が20上がる()
    {
        _target.Defense = 5f;

        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.AreEqual(25f, _target.Defense);
    }

    // 解除されると、上げた分の守備力が元に戻る
    [Test]
    public void OnRemoved_守備力が元に戻る()
    {
        _target.Defense = 5f;
        var holy = _f.CreateHolyProtection();
        _f.Manager.TryApply(_target.Id, holy, _giver);

        _f.Manager.TryRemoveEffect(_target.Id, holy);

        Assert.AreEqual(5f, _target.Defense);
    }

    // 持続ターン(2)が切れて消えたときも、守備力が元に戻る
    [Test]
    public void TurnEnded_持続ターンが切れると守備力が元に戻る()
    {
        _target.Defense = 5f;
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        _f.TurnManager.EndTurn(_target);
        _f.TurnManager.EndTurn(_target);

        Assert.AreEqual(5f, _target.Defense);
    }

    // 持続ターンが残っている間(1ターン経過)は、守備力の上昇が続く
    [Test]
    public void TurnEnded_持続ターンが残っている間は守備力の上昇が続く()
    {
        _target.Defense = 5f;
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        _f.TurnManager.EndTurn(_target);

        Assert.AreEqual(25f, _target.Defense);
    }

    // 同名の護りを重ねて付けても、守備力の上昇は二重にならない(上書き: 解除→付与の順にフックが呼ばれる)
    [Test]
    public void OnApplied_同名で上書きしても守備力は二重に上がらない()
    {
        _target.Defense = 5f;
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.AreEqual(25f, _target.Defense);
    }

    // ---- 属性耐性 ----

    // 付与されると、無を除く7属性の耐性がそれぞれ0.1上がる(耐性エントリが無い状態から)
    [TestCaseSource(nameof(AllAttributes))]
    public void OnApplied_無を除く7属性の耐性が0点1上がる(AttributeType attribute)
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.AreEqual(0.1f, _target.GetAttributeResistance(attribute), 0.00001f);
    }

    // 無属性の耐性は上がらない(無属性は「属性を持たない攻撃」の扱いで耐性の対象にしない)
    [Test]
    public void OnApplied_無属性の耐性は上がらない()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.AreEqual(0f, _target.GetAttributeResistance(AttributeType.None));
    }

    // 既に耐性を持つ属性には加算される(火耐性0.2 → 0.3)
    [Test]
    public void OnApplied_既存の耐性に加算される()
    {
        _target.AttributeResistance = new System.Collections.Generic.List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = 0.2f },
        };

        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.AreEqual(0.3f, _target.GetAttributeResistance(AttributeType.Fire), 0.00001f);
    }

    // 解除されると、耐性は7属性とも元の値(0)に戻る
    [Test]
    public void OnRemoved_7属性の耐性が0に戻る()
    {
        var holy = _f.CreateHolyProtection();
        _f.Manager.TryApply(_target.Id, holy, _giver);

        _f.Manager.TryRemoveEffect(_target.Id, holy);

        foreach (var attribute in AllAttributes)
        {
            Assert.AreEqual(0f, _target.GetAttributeResistance(attribute), $"{attribute}");
        }
    }

    // 解除後の耐性は、浮動小数点の誤差が残らず元の値にきっちり戻る(書き込むときに小数第4位で丸める)
    [TestCase(0.2f)]
    [TestCase(0.45f)]
    [TestCase(0.05f)]
    public void OnRemoved_元の耐性にきっちり戻る(float original)
    {
        _target.AttributeResistance = new System.Collections.Generic.List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = original },
        };
        var holy = _f.CreateHolyProtection();
        _f.Manager.TryApply(_target.Id, holy, _giver);

        _f.Manager.TryRemoveEffect(_target.Id, holy);

        Assert.AreEqual(original, _target.GetAttributeResistance(AttributeType.Fire));
    }

    // 付与前から弱点(負の耐性)を持つキャラは、護りの間は弱点でなくなり(-0.05 → +0.05)、外れると弱点に戻る
    [Test]
    public void OnApplied_元から弱点のキャラは護りの間だけ弱点でなくなる()
    {
        _target.AttributeResistance = new System.Collections.Generic.List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Fire, Value = -0.05f },
        };
        var holy = _f.CreateHolyProtection();

        _f.Manager.TryApply(_target.Id, holy, _giver);
        Assert.AreEqual(0.05f, _target.GetAttributeResistance(AttributeType.Fire), 0.00001f, "護りの間");

        _f.Manager.TryRemoveEffect(_target.Id, holy);
        Assert.AreEqual(-0.05f, _target.GetAttributeResistance(AttributeType.Fire), "護りが外れたあと");
    }

    // 同名の護りを重ねて付けても、耐性の上昇は二重にならない
    [Test]
    public void OnApplied_同名で上書きしても耐性は二重に上がらない()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.AreEqual(0.1f, _target.GetAttributeResistance(AttributeType.Water), 0.00001f);
    }

    // 付与者(護りを付けたキャラ)の守備力・耐性は変わらない(上がるのは受けた側だけ)
    [Test]
    public void OnApplied_付与者のステータスは変わらない()
    {
        _giver.Defense = 3f;

        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.AreEqual(3f, _giver.Defense, "守備力");
        Assert.AreEqual(0f, _giver.GetAttributeResistance(AttributeType.Fire), "火耐性");
    }

    // ---- ダメージ計算への反映 ----

    // 守備力+20が効いて、被ダメージが20減る(攻撃力40・威力20: 60 → 40)
    [Test]
    public void Execute_守備力の上昇で被ダメージが減る()
    {
        var enemy = _f.Enemies[0];
        enemy.Attack = 40f;
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 20f), enemy, new AbilityMotionState(), _target);

        Assert.AreEqual(40, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 無を除く各属性の攻撃は、耐性+0.1が効いて1割減る((60 - 20) × 0.9 = 36)
    [TestCaseSource(nameof(AllAttributes))]
    public void Execute_属性攻撃は耐性の上昇で1割減る(AttributeType attribute)
    {
        var enemy = _f.Enemies[0];
        enemy.Attack = 40f;
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 20f, attribute: attribute), enemy, new AbilityMotionState(), _target);

        Assert.AreEqual(36, ReductionBattleFixture.DamageOf(request, 0, _target));
    }

    // 無属性の攻撃は耐性の対象外で、守備力の分だけ減る(60 - 20 = 40のまま)
    [Test]
    public void Execute_無属性攻撃は耐性の上昇では減らない()
    {
        var enemy = _f.Enemies[0];
        enemy.Attack = 40f;
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        var request = _f.Execute(_f.CreateAbility(AbilityTarget.Single, 20f, attribute: AttributeType.None), enemy, new AbilityMotionState(), _target);

        Assert.AreEqual(40, ReductionBattleFixture.DamageOf(request, 0, _target));
    }
}
