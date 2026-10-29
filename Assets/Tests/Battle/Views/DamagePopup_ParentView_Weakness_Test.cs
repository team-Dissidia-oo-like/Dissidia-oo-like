using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;

// 弱点を突いたヒットのダメージ数値: DamagePopup_ParentView が、弱点の印(IsWeakness)の付いたヒットを弱点用の単発プレハブで出すことの検証。
// 根拠: Spec-Documents(ticket/328、PR #78) システム/アビリティ実行.md「属性弱点」(弱点を突いたヒットのダメージ数値は、弱点用の見た目で出る)・
//       登場クラス DamagePopup_ParentView(単発用・クリティカル用・合計用でプレハブを分けて持つ。弱点を突いたヒットは弱点用の単発プレハブで出す)
// 設計書から決めきれず、こう仮定した点(実装の名前が違えばこのファイルだけ直す):
// - 弱点用の単発プレハブを入れる private な SerializeField の名前は _weaknessHitDamagePopupPrefab(クリティカル用の _criticalHitDamagePopupPrefab に揃えた)
// - 弱点用のプレハブが未設定(null)の場合の挙動は決めない(検証しない)
// 決定事項(ユーザー): 同じヒットがクリティカルと弱点の両方に当たったときは、クリティカル用と弱点用の両方のプレハブを生成し、2つの生成位置はずらす(ずらし方の値は決めない)
// 仮定: クリティカル用プレハブの欄は既存の _criticalHitDamagePopupPrefab
// 印は AbilityExecutor の実際の出力を使い、手で作った内訳は使わない
public class DamagePopup_ParentView_Weakness_Test
{
    List<Object> _created;
    ReductionBattleFixture _f;
    CriticalBattleFixture _cf;

    DamagePopup_ParentView _parentView;
    FieldCharacter_ParentView _fieldCharacterParentView;
    RectTransform _canvasRectTransform;
    AbilityMotionState _abilityMotionState;
    CharacterStatus _attacker;
    CharacterStatus _target;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        _f = ReductionBattleFixture.Create(playerCount: 1, enemyCount: 1);
        _attacker = _f.Enemies[0];
        _target = _f.Players[0];
        _attacker.Attack = 20f;
        _f.AssertParticipants(_attacker, _target);

        _parentView = Spawn(new GameObject("DamagePopup_ParentView", typeof(RectTransform))).AddComponent<DamagePopup_ParentView>();
        _fieldCharacterParentView = Spawn(new GameObject("FieldCharacter_ParentView", typeof(RectTransform))).AddComponent<FieldCharacter_ParentView>();

        _canvasRectTransform = (RectTransform)Spawn(new GameObject("Canvas", typeof(RectTransform))).transform;
        _canvasRectTransform.sizeDelta = new Vector2(1920, 1080);

        var camera = Spawn(new GameObject("Camera")).AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 1, -10);

        SetPrivateField(_parentView, "_canvasRectTransform", _canvasRectTransform);
        SetPrivateField(_parentView, "_worldCamera", camera);
        SetPrivateField(_parentView, "_hitDamagePopupPrefab", CreatePopupPrefab("HitDamagePopup"));
        SetPrivateField(_parentView, "_criticalHitDamagePopupPrefab", CreatePopupPrefab("CriticalHitDamagePopup"));
        SetPrivateField(_parentView, "_weaknessHitDamagePopupPrefab", CreatePopupPrefab("WeaknessHitDamagePopup"));
        SetPrivateField(_parentView, "_totalDamagePopupPrefab", CreatePopupPrefab("TotalDamagePopup"));
        SetPrivateField(_parentView, "_hitPositionJitterRange", 0f);

        _abilityMotionState = new AbilityMotionState();
        _parentView.Construct(_abilityMotionState, _fieldCharacterParentView, new TotalDamagePopupState());
        AddAllyTransform(_target.PartyIndex, CreateWorldTransform());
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
        _created.Clear();
        _f.Dispose();
        _cf?.Dispose();
    }

    // 弱点を突いたヒットは、弱点用のプレハブで1件出て、通常の単発用プレハブでは出ない
    [Test]
    public void OnHit_弱点のヒットは弱点用ポップアップだけが生成される()
    {
        WeaknessTestHelper.SetResistance(_target, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(), _attacker, _abilityMotionState, _target);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("WeaknessHitDamagePopup"));
        Assert.AreEqual(0, CountPopups("HitDamagePopup"));
    }

    // 弱点でないヒットは、通常の単発用プレハブで出て、弱点用では出ない
    [Test]
    public void OnHit_弱点でないヒットは通常のポップアップだけが生成される()
    {
        _f.Execute(Attack(), _attacker, _abilityMotionState, _target);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("HitDamagePopup"));
        Assert.AreEqual(0, CountPopups("WeaknessHitDamagePopup"));
    }

    // 弱点のポップアップにも、弱点倍率を含む実際のダメージ(40 × 1.5 = 60)が表示される
    [Test]
    public void OnHit_弱点のポップアップにはダメージ数値が表示される()
    {
        WeaknessTestHelper.SetResistance(_target, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(), _attacker, _abilityMotionState, _target);

        _abilityMotionState.NotifyHit();

        var popup = _canvasRectTransform.Cast<Transform>().Single(t => t.name.StartsWith("WeaknessHitDamagePopup"));
        Assert.AreEqual("60", popup.GetComponentInChildren<TextMeshProUGUI>().text);
    }

    // ダメージが0でも弱点を突いたヒットなら、弱点用のポップアップで出る
    [Test]
    public void OnHit_ダメージ0の弱点のヒットでも弱点用ポップアップが生成される()
    {
        WeaknessTestHelper.SetResistance(_target, AttributeType.Fire, -0.5f);
        _target.Defense = 1000f;
        _f.Execute(Attack(), _attacker, _abilityMotionState, _target);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("WeaknessHitDamagePopup"));
    }

    // 多段ヒットでは、ヒットごとに弱点用のポップアップが出る(3ヒットなら3件)
    [Test]
    public void OnHit_多段ヒットではヒットごとに弱点用ポップアップが生成される()
    {
        WeaknessTestHelper.SetResistance(_target, AttributeType.Fire, -0.5f);
        _f.Execute(Attack(attackCount: 3), _attacker, _abilityMotionState, _target);

        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyHit();

        Assert.AreEqual(3, CountPopups("WeaknessHitDamagePopup"));
        Assert.AreEqual(0, CountPopups("HitDamagePopup"));
    }

    // クリティカルかつ弱点のヒットでは、クリティカル用と弱点用のポップアップが1つずつ生成され、通常用は生成されない
    [Test]
    public void OnHit_クリティカルかつ弱点なら両方のポップアップが1つずつ生成される()
    {
        ExecuteCriticalAttack(weak: true, critical: true);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("CriticalHitDamagePopup"));
        Assert.AreEqual(1, CountPopups("WeaknessHitDamagePopup"));
        Assert.AreEqual(0, CountPopups("HitDamagePopup"));
    }

    // クリティカルかつ弱点のヒットでは、2つのポップアップに同じダメージ数値(40 x 1.5 x 1.5 = 90)が表示される
    [Test]
    public void OnHit_クリティカルかつ弱点なら両方に同じダメージ数値が表示される()
    {
        ExecuteCriticalAttack(weak: true, critical: true);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual("90", TextOf("CriticalHitDamagePopup"));
        Assert.AreEqual("90", TextOf("WeaknessHitDamagePopup"));
    }

    // クリティカルかつ弱点のヒットでは、2つのポップアップの生成位置が同じではない(重ならないようずらす。ずらし方の値は問わない)
    [Test]
    public void OnHit_クリティカルかつ弱点なら2つの生成位置が異なる()
    {
        ExecuteCriticalAttack(weak: true, critical: true);

        _abilityMotionState.NotifyHit();

        var critical = PopupOf("CriticalHitDamagePopup");
        var weakness = PopupOf("WeaknessHitDamagePopup");
        Assert.IsTrue(critical.position != weakness.position || critical.anchoredPosition != weakness.anchoredPosition);
    }

    // クリティカルだけのヒットは、これまでどおりクリティカル用が1つだけ生成される
    [Test]
    public void OnHit_クリティカルだけならクリティカル用ポップアップだけが生成される()
    {
        ExecuteCriticalAttack(weak: false, critical: true);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("CriticalHitDamagePopup"));
        Assert.AreEqual(0, CountPopups("WeaknessHitDamagePopup"));
        Assert.AreEqual(0, CountPopups("HitDamagePopup"));
    }

    // 弱点だけのヒットは(クリティカル用プレハブがあっても)弱点用が1つだけ生成される
    [Test]
    public void OnHit_弱点だけなら弱点用ポップアップだけが生成される()
    {
        ExecuteCriticalAttack(weak: true, critical: false);

        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("WeaknessHitDamagePopup"));
        Assert.AreEqual(0, CountPopups("CriticalHitDamagePopup"));
        Assert.AreEqual(0, CountPopups("HitDamagePopup"));
    }

    // 攻撃者に確実に通るクリティカル率を付けるか(critical)、対象の火耐性を弱点にするか(weak)を選んで技を使う
    void ExecuteCriticalAttack(bool weak, bool critical)
    {
        _cf = CriticalBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var attacker = _cf.Enemies[0];
        var target = _cf.Players[0];
        attacker.Attack = CriticalBattleFixture.UserAttack;
        _cf.Base.AssertParticipants(attacker, target);
        if (critical)
        {
            _cf.Give(attacker, _cf.CreateCriticalRateBuff("率", 1f, onlyWhenTargetHasNoBuffs: false));
            _cf.Random.Enqueue(0);
        }
        if (weak)
        {
            WeaknessTestHelper.SetResistance(target, AttributeType.Fire, -0.5f);
        }
        _cf.Execute(_cf.Base.CreateAbility(AbilityTarget.Single, CriticalBattleFixture.Power, 1, AttributeType.Fire), attacker, _abilityMotionState, target);
    }

    RectTransform PopupOf(string prefabNamePrefix) =>
        (RectTransform)_canvasRectTransform.Cast<Transform>().Single(t => t.name.StartsWith(prefabNamePrefix));

    string TextOf(string prefabNamePrefix) => PopupOf(prefabNamePrefix).GetComponentInChildren<TextMeshProUGUI>().text;

    AbilityDataAsset Attack(int attackCount = 1) => _f.CreateAbility(AbilityTarget.Single, 20f, attackCount, AttributeType.Fire);

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        field.SetValue(target, value);
    }

    void AddAllyTransform(int partyIndex, Transform transform)
    {
        var field = typeof(FieldCharacter_ParentView).GetField("_allyTransforms", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "private field '_allyTransforms' が見つかりません");
        var list = (List<Transform>)field.GetValue(_fieldCharacterParentView);
        while (list.Count <= partyIndex) list.Add(null);
        list[partyIndex] = transform;
    }

    // canvasRectTransform配下に生成された子のうち、指定したプレハブ名(Instantiate時の"(Clone)"接尾辞込み)に前方一致する件数を数える
    int CountPopups(string prefabNamePrefix)
    {
        return _canvasRectTransform.Cast<Transform>().Count(t => t.name.StartsWith(prefabNamePrefix));
    }

    Transform CreateWorldTransform()
    {
        var obj = Spawn(new GameObject("Target"));
        obj.transform.position = new Vector3(0, 0, 5);
        return obj.transform;
    }

    GameObject CreatePopupPrefab(string name)
    {
        var prefabObj = Spawn(new GameObject(name, typeof(RectTransform)));

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(prefabObj.transform);
        var text = textObj.AddComponent<TextMeshProUGUI>();

        var view = prefabObj.AddComponent<DamagePopup_View>();
        SetPrivateField(view, "_damageText", text);
        SetPrivateField(view, "_playJumpAnimation", false); // テストではジャンプ演出(DOTween)の発生源を減らすため無効化する

        return prefabObj;
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
