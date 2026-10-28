using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using R3;

// DamagePopup_ParentViewはVContainerの[Inject]経由で呼ばれるConstructだが、Constructは通常のpublicメソッドのため、
// テストではVContainerを経由せず直接Constructを呼び出し、AbilityMotionState/FieldCharacter_ParentView/TotalDamagePopupStateを
// 手動で構築したものを渡す。
// SpawnPopupが生成するDamagePopup_ViewのSetupはDOTween(DOVirtual.DelayedCall)経由で自壊するため、
// その消滅タイミング(NotifyDisappearedが実際に呼ばれるタイミング)自体はこのテストでは検証しない(PlayModeテスト環境が無いため)。
// ここではOnHit/OnMotionFinishedを起点とした、TotalDamagePopupState.NotifySpawned/NotifyDisappearedの呼び分けと
// ポップアップの生成件数が、Setup呼び出し直後に同期的に確定する範囲で正しいことを検証する。
public class DamagePopup_ParentView_Test
{
    List<Object> _created;

    DamagePopup_ParentView _parentView;
    FieldCharacter_ParentView _fieldCharacterParentView;
    RectTransform _canvasRectTransform;
    AbilityMotionState _abilityMotionState;
    TotalDamagePopupState _totalDamagePopupState;

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();

        _parentView = Spawn(new GameObject("DamagePopup_ParentView", typeof(RectTransform))).AddComponent<DamagePopup_ParentView>();
        _fieldCharacterParentView = Spawn(new GameObject("FieldCharacter_ParentView", typeof(RectTransform))).AddComponent<FieldCharacter_ParentView>();

        _canvasRectTransform = (RectTransform)Spawn(new GameObject("Canvas", typeof(RectTransform))).transform;
        _canvasRectTransform.sizeDelta = new Vector2(1920, 1080);

        var camera = Spawn(new GameObject("Camera")).AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 1, -10);

        SetPrivateField(_parentView, "_canvasRectTransform", _canvasRectTransform);
        SetPrivateField(_parentView, "_worldCamera", camera);
        SetPrivateField(_parentView, "_hitDamagePopupPrefab", CreatePopupPrefab("HitDamagePopup"));
        SetPrivateField(_parentView, "_totalDamagePopupPrefab", CreatePopupPrefab("TotalDamagePopup"));
        SetPrivateField(_parentView, "_hitPositionJitterRange", 0f);

        _abilityMotionState = new AbilityMotionState();
        _totalDamagePopupState = new TotalDamagePopupState();

        _parentView.Construct(_abilityMotionState, _fieldCharacterParentView, _totalDamagePopupState);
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
    }

    // 単発ヒット(RequestMotionのHits.Countが1、境界値未満)の場合、終了時合計ポップアップは生成されず、
    // TotalDamagePopupStateも変化しないことを検証する
    [Test]
    public void OnMotionFinished_Hitsが1件のときは合計ポップアップを生成しない()
    {
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        AddAllyTransform(0, CreateWorldTransform());

        // NotifyHitは呼ばない: 単発ヒット用ポップアップ生成(OnHit)はこのテストの検証対象ではなく、
        // pendingHitCount<2によるOnMotionFinished側の早期returnはHits.Countのみで判定されるため不要
        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) }),
        }, AttributeType.None, AttackType.Melee));

        _abilityMotionState.NotifyMotionFinished();

        Assert.IsFalse(_totalDamagePopupState.IsVisible.CurrentValue);
        Assert.AreEqual(0, CountPopups("TotalDamagePopup"));
    }

    // RequestMotionが一度も呼ばれていない(Hits.Countが既定値の0)場合も、合計ポップアップは生成されないことを検証する
    [Test]
    public void OnMotionFinished_RequestMotion未呼び出し_pendingHitCountが0のときは合計ポップアップを生成しない()
    {
        _abilityMotionState.NotifyMotionFinished();

        Assert.IsFalse(_totalDamagePopupState.IsVisible.CurrentValue);
        Assert.AreEqual(0, CountPopups("TotalDamagePopup"));
    }

    // 2ヒット(境界値、単発ではない)の場合、合計ポップアップが生成されTotalDamagePopupStateがNotifySpawnedされることを検証する。
    // NotifyDisappearedはDamagePopup_View側の自壊(DOVirtual.DelayedCall)経由でしか呼ばれないため、
    // このSetup呼び出し直後の時点ではまだIsVisibleがtrueのままであることも合わせて確認する。
    // (各ヒットのNotifyHitは単発ヒット用ポップアップ(OnHit)も併せて生成するが、本テストでは合計ポップアップの件数のみを見る)
    [Test]
    public void OnMotionFinished_Hitsが2件のときは合計ポップアップを生成しIsVisibleがtrueになる()
    {
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        AddAllyTransform(0, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 15) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyHit();

        _abilityMotionState.NotifyMotionFinished();

        Assert.IsTrue(_totalDamagePopupState.IsVisible.CurrentValue);
        Assert.AreEqual(1, CountPopups("TotalDamagePopup"));
    }

    // 全体攻撃などで複数対象に合計ダメージが発生した場合、対象ごとに1件ずつ合計ポップアップが生成されることを検証する
    [Test]
    public void OnMotionFinished_対象が2体のときはポップアップも2件生成される()
    {
        var targetA = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        var targetB = CreateCharacter("B", CharacterTeam.Player, partyIndex: 1);
        AddAllyTransform(0, CreateWorldTransform());
        AddAllyTransform(1, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(targetA, 10), new AbilityHitTargetDamage(targetB, 5) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(targetA, 8), new AbilityHitTargetDamage(targetB, 3) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyHit();

        _abilityMotionState.NotifyMotionFinished();

        Assert.IsTrue(_totalDamagePopupState.IsVisible.CurrentValue);
        Assert.AreEqual(2, CountPopups("TotalDamagePopup"));
    }

    // 対象キャラクターに対応するTransformが見つからない場合、ポップアップは生成されずエラーログが出るが、
    // NotifySpawnedと対にするためonDisappeared(NotifyDisappeared)が同期的に呼ばれ、
    // 結果としてIsVisibleは(一瞬trueになった後)falseに戻ることを検証する
    [Test]
    public void OnMotionFinished_対応するTransformが無い場合はSpawnとDisappearedが対になりIsVisibleはfalseに戻る()
    {
        // _allyTransformsに何も追加しないため、PartyIndex=0のPlayerキャラは解決に失敗する
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 5) }),
        }, AttributeType.None, AttackType.Melee));

        var received = new List<bool>();
        using var subscription = _totalDamagePopupState.IsVisible.Subscribe(v => received.Add(v));

        // Transform未解決のためOnHit(単発ヒット用ポップアップ、2回分)とOnMotionFinished(合計ポップアップ)の
        // 双方から想定内のDebug.LogErrorが出るため、この区間のみ抑制する
        LogAssert.ignoreFailingMessages = true;
        try
        {
            _abilityMotionState.NotifyHit();
            _abilityMotionState.NotifyHit();
            _abilityMotionState.NotifyMotionFinished();
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.IsFalse(_totalDamagePopupState.IsVisible.CurrentValue);
        Assert.AreEqual(0, CountPopups("TotalDamagePopup"));
        CollectionAssert.AreEqual(new[] { false, true, false }, received); // 購読直後(false) → NotifySpawned(true) → NotifyDisappeared(false)
    }

    // 単発ヒット(OnHit)によるダメージポップアップ生成は、終了時合計とは無関係のためTotalDamagePopupStateに影響しないことを検証する
    [Test]
    public void OnHit_単発ヒットのポップアップはTotalDamagePopupStateへ影響しない()
    {
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        AddAllyTransform(0, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit(); // OnHitが発火し、単発ヒット用ポップアップが生成される

        Assert.IsFalse(_totalDamagePopupState.IsVisible.CurrentValue);
        Assert.AreEqual(1, CountPopups("HitDamagePopup")); // 単発ヒット用ポップアップ自体は生成される
        Assert.AreEqual(0, CountPopups("TotalDamagePopup"));
    }

    // ---- 回復ヒット(チケット#317) ----

    // 回復ヒットでは、回復用プレハブ(_healPopupPrefab)のポップアップが生成され、ダメージ用(_hitDamagePopupPrefab)は生成されない
    [Test]
    public void OnHit_回復ヒットでは回復用ポップアップだけが生成される()
    {
        SetPrivateField(_parentView, "_healPopupPrefab", CreatePopupPrefab("HealPopup"));
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        AddAllyTransform(0, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 60, isHeal: true) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("HealPopup"));
        Assert.AreEqual(0, CountPopups("HitDamagePopup"));
    }

    // 対象が複数の回復ヒットでは、対象ごとに1件ずつ回復用ポップアップが生成される
    [Test]
    public void OnHit_回復ヒットの対象が2体なら回復用ポップアップも2件生成される()
    {
        SetPrivateField(_parentView, "_healPopupPrefab", CreatePopupPrefab("HealPopup"));
        var targetA = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        var targetB = CreateCharacter("B", CharacterTeam.Player, partyIndex: 1);
        AddAllyTransform(0, CreateWorldTransform());
        AddAllyTransform(1, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(targetA, 60, isHeal: true), new AbilityHitTargetDamage(targetB, 60, isHeal: true) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();

        Assert.AreEqual(2, CountPopups("HealPopup"));
    }

    // 回復ヒットでは TotalDamagePopupState.NotifySpawned が呼ばれず、IsVisible は false のまま
    [Test]
    public void OnHit_回復ヒットではTotalDamagePopupStateが変化しない()
    {
        SetPrivateField(_parentView, "_healPopupPrefab", CreatePopupPrefab("HealPopup"));
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        AddAllyTransform(0, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 60, isHeal: true) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();
        _abilityMotionState.NotifyMotionFinished();

        Assert.IsFalse(_totalDamagePopupState.IsVisible.CurrentValue);
        Assert.AreEqual(0, CountPopups("TotalDamagePopup"));
    }

    // 満タンの対象への回復でも、計算した回復量のポップアップが生成される(HPが変わらなくても表示する)
    [Test]
    public void OnHit_満タンの対象への回復でも回復用ポップアップが生成される()
    {
        SetPrivateField(_parentView, "_healPopupPrefab", CreatePopupPrefab("HealPopup"));
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        target.SetCurrentHp(target.MaxHp);
        AddAllyTransform(0, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 60, isHeal: true) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("HealPopup"));
    }

    // 回復ポップアップには、上限で頭打ちにならない計算値(HP80・Max100に回復60なら「60」)が表示される
    [Test]
    public void OnHit_回復ポップアップには計算した回復量がそのまま表示される()
    {
        SetPrivateField(_parentView, "_healPopupPrefab", CreatePopupPrefab("HealPopup"));
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        target.SetCurrentHp(80);
        AddAllyTransform(0, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 60, isHeal: true) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();

        var popup = _canvasRectTransform.Cast<Transform>().Single(t => t.name.StartsWith("HealPopup"));
        Assert.AreEqual("60", popup.GetComponentInChildren<TextMeshProUGUI>().text);
    }

    // ダメージヒットでは、回復用プレハブが設定されていてもダメージ用ポップアップだけが生成される
    [Test]
    public void OnHit_ダメージヒットでは回復用ポップアップは生成されない()
    {
        SetPrivateField(_parentView, "_healPopupPrefab", CreatePopupPrefab("HealPopup"));
        var target = CreateCharacter("A", CharacterTeam.Player, partyIndex: 0);
        AddAllyTransform(0, CreateWorldTransform());

        _abilityMotionState.RequestMotion(new AbilityMotionRequest("actor", "ability", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) }),
        }, AttributeType.None, AttackType.Melee));
        _abilityMotionState.NotifyHit();

        Assert.AreEqual(1, CountPopups("HitDamagePopup"));
        Assert.AreEqual(0, CountPopups("HealPopup"));
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        field.SetValue(target, value);
    }

    static List<Transform> GetTransformList(FieldCharacter_ParentView view, string fieldName)
    {
        var field = typeof(FieldCharacter_ParentView).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません");
        return (List<Transform>)field.GetValue(view);
    }

    void AddAllyTransform(int partyIndex, Transform transform)
    {
        var list = GetTransformList(_fieldCharacterParentView, "_allyTransforms");
        while (list.Count <= partyIndex) list.Add(null);
        list[partyIndex] = transform;
    }

    static CharacterStatus CreateCharacter(string name, CharacterTeam team, int partyIndex, int maxHp = 100)
    {
        var character = new CharacterStatus(name, name, null, team, speed: 10f, attack: 10f, defense: 0f, maxHp: maxHp);
        character.PartyIndex = partyIndex;
        return character;
    }

    // canvasRectTransform配下に生成された子のうち、指定したプレハブ名(Instantiate時の"(Clone)"接尾辞込み)に前方一致する件数を数える。
    // 単発ヒット用/終了時合計用の両ポップアップが同じCanvas配下に生成されるため、種類別に数えるために使う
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
