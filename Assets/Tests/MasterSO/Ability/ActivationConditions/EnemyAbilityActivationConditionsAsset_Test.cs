using System.Linq;
using NUnit.Framework;
using UnityEditor;

// Addressable配下の実アセット(トライオン・モリコーのアビリティ)に、設計書(Spec-Documents システム/敵AI/発動条件.md「使われ方」)
// どおりの発動条件(ActivationConditions)が設定されていることを検証する。アセットの読み込みのみで、書き換えは行わない。
// 仕様:
// - とびつく(トライオン): 倒せる
// - ブレス(トライオン)・ほのお(モリコー): 火弱点の相手がいる(属性=火)
// - オイル(モリコー): 火耐性0以上が2体以上(属性=火、体数=2) かつ HP半分以下の相手がいない(HP割合=0.5)
// - 上記以外(かみつく・あばれる・かじる・超音波): 発動条件なし
// 設計書に無い前提: 各発動条件の設定項目は Attribute / RequiredCount / HpRatio のpublicフィールド
public class EnemyAbilityActivationConditionsAsset_Test
{
    const string LionDir = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Lion/";
    const string BatDir = "Assets/Project/Addressable/BattleData/Abilities/Enemies/Bat/";

    static AbilityDataAsset Load(string path)
    {
        var ability = AssetDatabase.LoadAssetAtPath<AbilityDataAsset>(path);
        Assert.IsNotNull(ability, $"アセットが読み込めないとこのテストの意味がないため: {path}");
        return ability;
    }

    // とびつくの発動条件は「倒せる」ただ1つである
    [Test]
    public void とびつくの発動条件は倒せるだけである()
    {
        var conditions = Load(LionDir + "とびつく.asset").ActivationConditions;

        Assert.AreEqual(1, conditions.Length);
        Assert.IsInstanceOf<CanDefeatConditionDataAsset>(conditions[0]);
    }

    // ブレス・ほのおの発動条件は「火弱点の相手がいる」(属性=火)ただ1つである
    [TestCase(LionDir + "ブレス.asset")]
    [TestCase(BatDir + "ほのお.asset")]
    public void ブレスとほのおの発動条件は火弱点の相手がいるだけである(string path)
    {
        var conditions = Load(path).ActivationConditions;

        Assert.AreEqual(1, conditions.Length);
        Assert.IsInstanceOf<AttributeWeakOpponentConditionDataAsset>(conditions[0]);
        Assert.AreEqual(AttributeType.Fire, ((AttributeWeakOpponentConditionDataAsset)conditions[0]).Attribute);
    }

    // オイルの発動条件は2つで、そのうち1つは「火耐性0以上が2体以上」(属性=火、体数=2)である
    [Test]
    public void オイルの発動条件に火耐性0以上が2体以上が含まれる()
    {
        var conditions = Load(BatDir + "オイル.asset").ActivationConditions;

        Assert.AreEqual(2, conditions.Length);
        var resistant = conditions.OfType<AttributeResistantOpponentCountConditionDataAsset>().SingleOrDefault();
        Assert.IsNotNull(resistant, "火耐性0以上の体数の条件が1つだけ設定されているはず");
        Assert.AreEqual(AttributeType.Fire, resistant.Attribute);
        Assert.AreEqual(2, resistant.RequiredCount);
    }

    // オイルの発動条件は2つで、そのうち1つは「HP半分以下の相手がいない」(HP割合=0.5)である
    [Test]
    public void オイルの発動条件にHP半分以下の相手がいないが含まれる()
    {
        var conditions = Load(BatDir + "オイル.asset").ActivationConditions;

        Assert.AreEqual(2, conditions.Length);
        var lowHpAbsent = conditions.OfType<LowHpOpponentAbsentConditionDataAsset>().SingleOrDefault();
        Assert.IsNotNull(lowHpAbsent, "HP割合の条件が1つだけ設定されているはず");
        Assert.AreEqual(0.5f, lowHpAbsent.HpRatio, 1e-6f);
    }

    // 発動条件の対象外のアビリティ(かみつく・あばれる・かじる・超音波)には発動条件が設定されていない
    [TestCase(LionDir + "かみつく.asset")]
    [TestCase(LionDir + "あばれる.asset")]
    [TestCase(BatDir + "かじる.asset")]
    [TestCase(BatDir + "超音波.asset")]
    public void 発動条件の無いアビリティには何も設定されていない(string path)
    {
        var conditions = Load(path).ActivationConditions;

        Assert.IsTrue(conditions == null || conditions.Length == 0, $"発動条件が設定されている: {path}");
    }

    // 発動条件の配列にnull(参照切れ・設定漏れ)の要素が無い
    [TestCase(LionDir + "とびつく.asset")]
    [TestCase(LionDir + "ブレス.asset")]
    [TestCase(BatDir + "ほのお.asset")]
    [TestCase(BatDir + "オイル.asset")]
    public void 発動条件にnullの要素が無い(string path)
    {
        var conditions = Load(path).ActivationConditions;

        CollectionAssert.AllItemsAreNotNull(conditions);
    }
}
