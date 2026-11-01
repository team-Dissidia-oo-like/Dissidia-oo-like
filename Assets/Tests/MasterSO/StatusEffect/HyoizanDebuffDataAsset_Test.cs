using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// 憑依斬のデバフ(HyoizanDebuffDataAsset: 濡鳥の怨念・青龍の威圧)の倍率・耐性ダウン・相互排他を、StatusEffectManagerを通した付与・解除で検証する。
// 根拠: Spec-Documents システム/状態効果/憑依斬のデバフ.md(ゲームとしての仕様の表、片方が付くともう片方は消える、耐性0のキャラは弱点になる)、
//       設計判断/状態効果/個別効果.md D-244(DamageDealtMultiplier。既定は1)・D-246(相互排他の派生。付与では競合デバフを先に消してから自分の耐性を下げる。
//       耐性の書き込みは CharacterStatus.AddAttributeResistance)・D-247(1段階 = 0.125)、
//       D-195(耐性は属性ごとのエントリを加減算し、無ければ付与時に追加する)・D-197(被ダメージの倍率は掛け合わせる)
// 設計書から決めきれず、こう仮定した点:
// - フィールド名と値の持ち方は HyoizanDebuffTestAssets の冒頭コメントを参照
// - DamageDealtMultiplier は DamageTakenMultiplier と同じく StatusEffectDataAsset の public virtual な float プロパティ(既定は1)
// - 青龍の威圧の被ダメージ増加は DamageTakenMultiplier が 1.02 を返す形(設計判断のゲートで落とした候補「DamageTakenMultiplier が1より大きい値を返す形」)。
//   持続中ずっと効くので IsConsumedByHit は false
public class HyoizanDebuffDataAsset_Test
{
    static readonly AttributeType[] AttributesOtherThanWater =
    {
        AttributeType.None, AttributeType.Fire, AttributeType.Thunder, AttributeType.Wind,
        AttributeType.Earth, AttributeType.Light, AttributeType.Dark,
    };

    static readonly AttributeType[] AttributesOtherThanWind =
    {
        AttributeType.None, AttributeType.Fire, AttributeType.Water, AttributeType.Thunder,
        AttributeType.Earth, AttributeType.Light, AttributeType.Dark,
    };

    ReductionBattleFixture _f;
    HyoizanDebuffTestAssets _assets;
    CharacterStatus _target; // デバフを付けられる敵
    CharacterStatus _giver;  // デバフを付けたサムライ(付与者)

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _assets = new HyoizanDebuffTestAssets();
        _target = _f.Enemies[0];
        _giver = _f.Players[0];
        _f.AssertParticipants(_target, _giver);
    }

    [TearDown]
    public void TearDown()
    {
        _assets.Dispose();
        _f.Dispose();
    }

    // ---- クラスの形 ----

    // HyoizanDebuffDataAsset は相互排他のデバフ(MutuallyExclusiveDebuffDataAsset)の派生である
    [Test]
    public void HyoizanDebuffDataAssetはMutuallyExclusiveDebuffDataAssetの派生である()
    {
        Assert.IsInstanceOf<MutuallyExclusiveDebuffDataAsset>(_assets.CreateNureba());
    }

    // 基底の与ダメージ倍率の既定は1(倍率を持たない素のデバフ・バフ・被ダメージ軽減のバフは与ダメージを変えない)
    [Test]
    public void DamageDealtMultiplier_倍率を持たない効果は1()
    {
        Assert.AreEqual(1f, _f.CreateDebuff("素のデバフ").DamageDealtMultiplier, "素のデバフ");
        Assert.AreEqual(1f, _f.CreateBuff("素のバフ").DamageDealtMultiplier, "素のバフ");
        Assert.AreEqual(1f, _f.CreateFocus().DamageDealtMultiplier, "気合(被ダメージ軽減)");
    }

    // ---- 倍率 ----

    // 濡鳥の怨念の与ダメージ倍率は0.97(3%減)
    [Test]
    public void DamageDealtMultiplier_濡鳥の怨念は0点97()
    {
        Assert.AreEqual(0.97f, _assets.CreateNureba().DamageDealtMultiplier, 0.00001f);
    }

    // 青龍の威圧の与ダメージ倍率は0.97(3%減)
    [Test]
    public void DamageDealtMultiplier_青龍の威圧は0点97()
    {
        Assert.AreEqual(0.97f, _assets.CreateSeiryu().DamageDealtMultiplier, 0.00001f);
    }

    // 濡鳥の怨念は被ダメージを変えない(倍率1)
    [Test]
    public void DamageTakenMultiplier_濡鳥の怨念は1()
    {
        Assert.AreEqual(1f, _assets.CreateNureba().DamageTakenMultiplier, 0.00001f);
    }

    // 青龍の威圧の被ダメージ倍率は1.02(2%増)
    [Test]
    public void DamageTakenMultiplier_青龍の威圧は1点02()
    {
        Assert.AreEqual(1.02f, _assets.CreateSeiryu().DamageTakenMultiplier, 0.00001f);
    }

    // 青龍の威圧の被ダメージ増加は1ヒットで外れない(持続中ずっと効く)
    [Test]
    public void IsConsumedByHit_青龍の威圧の被ダメージ増加は1ヒットで外れない()
    {
        Assert.IsFalse(_assets.CreateSeiryu().IsConsumedByHit);
    }

    // ---- 耐性ダウン: 付与 ----

    // 濡鳥の怨念が付くと、水耐性が0.125下がる(耐性0のキャラは -0.125)
    [Test]
    public void OnApplied_濡鳥の怨念は水耐性を0点125下げる()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(-0.125f, _target.GetAttributeResistance(AttributeType.Water), 0.00001f);
    }

    // 濡鳥の怨念は、水以外の属性の耐性を変えない
    [TestCaseSource(nameof(AttributesOtherThanWater))]
    public void OnApplied_濡鳥の怨念は水以外の耐性を変えない(AttributeType attribute)
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(0f, _target.GetAttributeResistance(attribute));
    }

    // 青龍の威圧が付くと、風耐性が0.25下がる(耐性0のキャラは -0.25)
    [Test]
    public void OnApplied_青龍の威圧は風耐性を0点25下げる()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateSeiryu(), _giver);

        Assert.AreEqual(-0.25f, _target.GetAttributeResistance(AttributeType.Wind), 0.00001f);
    }

    // 青龍の威圧は、風以外の属性の耐性を変えない
    [TestCaseSource(nameof(AttributesOtherThanWind))]
    public void OnApplied_青龍の威圧は風以外の耐性を変えない(AttributeType attribute)
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateSeiryu(), _giver);

        Assert.AreEqual(0f, _target.GetAttributeResistance(attribute));
    }

    // 既に水耐性を持つキャラには減算される(0.5 → 0.375)
    [Test]
    public void OnApplied_既存の耐性から減算される()
    {
        _target.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Water, Value = 0.5f },
        };

        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(0.375f, _target.GetAttributeResistance(AttributeType.Water), 0.00001f);
    }

    // 耐性0のキャラは、濡鳥の怨念が付くと水が弱点になる
    [Test]
    public void OnApplied_耐性0のキャラは濡鳥の怨念で水が弱点になる()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        Assert.IsTrue(_target.IsWeakTo(AttributeType.Water));
    }

    // 耐性0のキャラは、青龍の威圧が付くと風が弱点になる
    [Test]
    public void OnApplied_耐性0のキャラは青龍の威圧で風が弱点になる()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateSeiryu(), _giver);

        Assert.IsTrue(_target.IsWeakTo(AttributeType.Wind));
    }

    // 付与者(サムライ)の耐性は変わらない(下がるのは付けられた側だけ)
    [Test]
    public void OnApplied_付与者の耐性は変わらない()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(0f, _giver.GetAttributeResistance(AttributeType.Water));
    }

    // 同名のデバフを重ねて付けても、耐性の低下は二重にならない(上書き)
    [Test]
    public void OnApplied_同名で上書きしても耐性は二重に下がらない()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        Assert.AreEqual(-0.125f, _target.GetAttributeResistance(AttributeType.Water), 0.00001f);
    }

    // 対象が null(キャラを解決できなかった)なら、付与のフックは何もせず例外も出さない(D-107)
    [Test]
    public void OnApplied_対象がnullなら何もしない()
    {
        var debuff = _assets.CreateNureba();

        Assert.DoesNotThrow(() => debuff.OnApplied(null, _f.Manager));
    }

    // ---- 耐性ダウン: 解除 ----

    // 解除されると、下げた分の水耐性が元に戻る(-0.125 → 0)
    [Test]
    public void OnRemoved_水耐性が元に戻る()
    {
        var nureba = _assets.CreateNureba();
        _f.Manager.TryApply(_target.Id, nureba, _giver);

        _f.Manager.TryRemoveEffect(_target.Id, nureba);

        Assert.AreEqual(0f, _target.GetAttributeResistance(AttributeType.Water));
    }

    // 解除されると、もとから持っていた耐性に戻る(0.5 → 0.375 → 0.5)
    [Test]
    public void OnRemoved_もとの耐性に戻る()
    {
        _target.AttributeResistance = new List<AttributeTypeResistanceEntry>
        {
            new AttributeTypeResistanceEntry { Type = AttributeType.Wind, Value = 0.5f },
        };
        var seiryu = _assets.CreateSeiryu();
        _f.Manager.TryApply(_target.Id, seiryu, _giver);

        _f.Manager.TryRemoveEffect(_target.Id, seiryu);

        Assert.AreEqual(0.5f, _target.GetAttributeResistance(AttributeType.Wind));
    }

    // 解除されると、弱点ではなくなる
    [Test]
    public void OnRemoved_弱点でなくなる()
    {
        var nureba = _assets.CreateNureba();
        _f.Manager.TryApply(_target.Id, nureba, _giver);

        _f.Manager.TryRemoveEffect(_target.Id, nureba);

        Assert.IsFalse(_target.IsWeakTo(AttributeType.Water));
    }

    // 持続ターン(4)が切れて消えたときも、耐性が元に戻る
    [Test]
    public void TurnEnded_持続ターンが切れると耐性が元に戻る()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        for (var i = 0; i < 4; i++)
        {
            _f.TurnManager.EndTurn(_target);
        }

        Assert.AreEqual(0f, _target.GetAttributeResistance(AttributeType.Water));
    }

    // 持続ターンが残っている間(3ターン経過)は、耐性の低下が続く
    [Test]
    public void TurnEnded_持続ターンが残っている間は耐性の低下が続く()
    {
        _f.Manager.TryApply(_target.Id, _assets.CreateNureba(), _giver);

        for (var i = 0; i < 3; i++)
        {
            _f.TurnManager.EndTurn(_target);
        }

        Assert.AreEqual(-0.125f, _target.GetAttributeResistance(AttributeType.Water), 0.00001f);
    }

    // 対象が null なら、解除のフックは何もせず例外も出さない(D-107)
    [Test]
    public void OnRemoved_対象がnullなら何もしない()
    {
        var debuff = _assets.CreateNureba();

        Assert.DoesNotThrow(() => debuff.OnRemoved(null, _f.Manager));
    }

    // ---- 相互排他 ----

    // 濡鳥の怨念が付いているところに青龍の威圧を付けると、濡鳥の怨念は消え、青龍の威圧だけが残る
    [Test]
    public void TryApply_濡鳥の後に青龍を付けると青龍だけが残る()
    {
        var (nureba, seiryu) = _assets.CreatePair();
        _f.Manager.TryApply(_target.Id, nureba, _giver);

        _f.Manager.TryApply(_target.Id, seiryu, _giver);

        CollectionAssert.AreEqual(
            new StatusEffectDataAsset[] { seiryu },
            _f.Manager.GetActiveEffects(_target.Id).Select(e => e.Asset).ToList());
    }

    // 青龍の威圧が付いているところに濡鳥の怨念を付けると、青龍の威圧は消え、濡鳥の怨念だけが残る
    [Test]
    public void TryApply_青龍の後に濡鳥を付けると濡鳥だけが残る()
    {
        var (nureba, seiryu) = _assets.CreatePair();
        _f.Manager.TryApply(_target.Id, seiryu, _giver);

        _f.Manager.TryApply(_target.Id, nureba, _giver);

        CollectionAssert.AreEqual(
            new StatusEffectDataAsset[] { nureba },
            _f.Manager.GetActiveEffects(_target.Id).Select(e => e.Asset).ToList());
    }

    // 濡鳥→青龍と付け替えると、水耐性は元に戻り、風耐性だけが下がる
    [Test]
    public void TryApply_濡鳥から青龍に付け替えると水耐性は戻り風耐性が下がる()
    {
        var (nureba, seiryu) = _assets.CreatePair();
        _f.Manager.TryApply(_target.Id, nureba, _giver);

        _f.Manager.TryApply(_target.Id, seiryu, _giver);

        Assert.AreEqual(0f, _target.GetAttributeResistance(AttributeType.Water), "水耐性");
        Assert.AreEqual(-0.25f, _target.GetAttributeResistance(AttributeType.Wind), 0.00001f, "風耐性");
    }

    // 青龍→濡鳥と付け替えると、風耐性は元に戻り、水耐性だけが下がる
    [Test]
    public void TryApply_青龍から濡鳥に付け替えると風耐性は戻り水耐性が下がる()
    {
        var (nureba, seiryu) = _assets.CreatePair();
        _f.Manager.TryApply(_target.Id, seiryu, _giver);

        _f.Manager.TryApply(_target.Id, nureba, _giver);

        Assert.AreEqual(0f, _target.GetAttributeResistance(AttributeType.Wind), "風耐性");
        Assert.AreEqual(-0.125f, _target.GetAttributeResistance(AttributeType.Water), 0.00001f, "水耐性");
    }

    // 青龍→濡鳥と付け替えると、青龍の被ダメージ増加も外れる(被ダメージ倍率は1に戻る)
    [Test]
    public void TryApply_青龍から濡鳥に付け替えると被ダメージ増加が外れる()
    {
        var (nureba, seiryu) = _assets.CreatePair();
        _f.Manager.TryApply(_target.Id, seiryu, _giver);

        _f.Manager.TryApply(_target.Id, nureba, _giver);

        Assert.AreEqual(1f, _f.Manager.GetDamageTakenMultiplier(_target.Id, includeOneHit: true), 0.00001f);
    }

    // 競合相手が付いていなければ、自分が付くだけで他の効果は消えない
    [Test]
    public void TryApply_競合相手が無ければ他の効果は消えない()
    {
        var (nureba, _) = _assets.CreatePair();
        var other = _f.CreateDebuff("別のデバフ");
        _f.Manager.TryApply(_target.Id, other, _giver);

        _f.Manager.TryApply(_target.Id, nureba, _giver);

        Assert.IsTrue(_f.Has(_target, other), "別のデバフ");
        Assert.IsTrue(_f.Has(_target, nureba), "濡鳥の怨念");
    }
}
