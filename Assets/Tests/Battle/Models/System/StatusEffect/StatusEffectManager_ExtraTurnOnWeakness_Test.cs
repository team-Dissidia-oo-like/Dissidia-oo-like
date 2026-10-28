using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 三日月の兜の有無: StatusEffectManager.HasExtraTurnOnWeakness(キャラID) が、持ち主の効果に ExtraTurnOnWeaknessBuffDataAsset が1つでもあるかを答えることの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/状態効果/個別効果.md(三日月の兜・登場クラス ExtraTurnOnWeaknessBuffDataAsset/StatusEffectManager)、
//       設計判断/状態効果/個別効果.md D-226(アセットの名前や参照ではなく、型で「あるか」を尋ねる。持続ターンなど他の値は変えない)
// 設計書から決めきれず、こう仮定した点:
// - ExtraTurnOnWeaknessBuffDataAsset は引数なしで CreateInstance でき、BuffDataAsset と同じ Name・DurationTurns・Frame・Category を代入できる(中身は持たない目印)
// - キャラIDが存在しない(一覧に居ない)ときの答えは決めない(検証しない)
public class StatusEffectManager_ExtraTurnOnWeakness_Test
{
    ReductionBattleFixture _f;
    CharacterStatus _owner;
    CharacterStatus _other;
    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _owner = _f.Players[0];
        _other = _f.Players[1];
        _f.AssertParticipants(_owner, _other);
        _created = new List<Object>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _f.Dispose();
    }

    // 兜が付いていなければ false
    [Test]
    public void HasExtraTurnOnWeakness_兜が無ければfalse()
    {
        Assert.IsFalse(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // 兜を付けると true
    [Test]
    public void HasExtraTurnOnWeakness_兜が付くとtrue()
    {
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, CreateHelm(), _owner), "前提: 兜が付く");

        Assert.IsTrue(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // 兜は持ち主ごと: ほかのキャラが付けていても、付いていないキャラは false
    [Test]
    public void HasExtraTurnOnWeakness_ほかのキャラの兜は数えない()
    {
        Assert.IsTrue(_f.Manager.TryApply(_other.Id, CreateHelm(), _other), "前提: 別のキャラに兜が付く");

        Assert.IsFalse(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
        Assert.IsTrue(_f.Manager.HasExtraTurnOnWeakness(_other.Id));
    }

    // 付与者が別のキャラでも、持ち主に付いていれば true(憑依斬のように自分に付ける場合に限らない)
    [Test]
    public void HasExtraTurnOnWeakness_付与者が別のキャラでも持ち主に付いていればtrue()
    {
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, CreateHelm(), _other), "前提: 別のキャラが付与する");

        Assert.IsTrue(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // 名前だけ「三日月の兜」の素の BuffDataAsset は兜として数えない(名前や参照ではなく型で判定する)
    [Test]
    public void HasExtraTurnOnWeakness_同名でも素のBuffDataAssetなら数えない()
    {
        var lookalike = _f.CreateBuff("三日月の兜");
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, lookalike, _owner), "前提: 同名のバフが付く");

        Assert.IsFalse(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // ほかのバフ(別の型)が付いているだけなら false。兜と一緒に付いていれば true
    [Test]
    public void HasExtraTurnOnWeakness_ほかのバフに混ざっていても兜があればtrue()
    {
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, _f.CreateBuff("別のバフ"), _owner), "前提: 別のバフが付く");
        Assert.IsFalse(_f.Manager.HasExtraTurnOnWeakness(_owner.Id), "兜が無い間は false");

        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, CreateHelm(), _owner), "前提: 兜が付く");

        Assert.IsTrue(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // 兜を外すと false に戻る
    [Test]
    public void HasExtraTurnOnWeakness_兜を外すとfalseに戻る()
    {
        var helm = CreateHelm();
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, helm, _owner), "前提: 兜が付く");

        Assert.IsTrue(_f.Manager.TryRemoveEffect(_owner.Id, helm), "前提: 兜が外れる");

        Assert.IsFalse(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // 持続ターンが切れる(1ターンの兜が持ち主の手番の終わりで消える)と false に戻る
    [Test]
    public void HasExtraTurnOnWeakness_持続ターンが切れるとfalseに戻る()
    {
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, CreateHelm(duration: 1), _owner), "前提: 兜が付く");

        _f.TurnManager.EndTurn(_owner);

        Assert.IsFalse(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // 持続2ターンの兜は、持ち主の手番の終わり1回では残る
    [Test]
    public void HasExtraTurnOnWeakness_持続2ターンの兜は手番の終わり1回では残る()
    {
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, CreateHelm(duration: 2), _owner), "前提: 兜が付く");

        _f.TurnManager.EndTurn(_owner);

        Assert.IsTrue(_f.Manager.HasExtraTurnOnWeakness(_owner.Id));
    }

    // 兜は中身を持たない目印のバフ: BuffDataAsset の派生であり、攻撃力などの能力値も軽減も変えない
    [Test]
    public void ExtraTurnOnWeaknessBuffDataAsset_バフの派生で付けても能力値は変わらない()
    {
        var helm = CreateHelm();
        var attackBefore = _owner.Attack;
        var defenseBefore = _owner.Defense;

        Assert.IsInstanceOf<BuffDataAsset>(helm);
        Assert.IsTrue(_f.Manager.TryApply(_owner.Id, helm, _owner), "前提: 兜が付く");

        Assert.AreEqual(attackBefore, _owner.Attack);
        Assert.AreEqual(defenseBefore, _owner.Defense);
        Assert.AreEqual(1f, _f.Manager.GetDamageTakenMultiplier(_owner.Id, includeOneHit: true), "被ダメージ軽減も変わらない");
    }

    ExtraTurnOnWeaknessBuffDataAsset CreateHelm(int duration = 2)
    {
        var asset = ScriptableObject.CreateInstance<ExtraTurnOnWeaknessBuffDataAsset>();
        asset.Name = "三日月の兜";
        asset.DurationTurns = duration;
        asset.Frame = EffectFrame.Silver;
        asset.Category = BuffCategory.Other;
        _created.Add(asset);
        return asset;
    }
}
