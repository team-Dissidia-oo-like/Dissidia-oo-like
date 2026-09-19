using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

// FieldCharacter_ParentView.ConstructはHpStopperReleaseNoticeState.OnNoticeRequestedを購読し、
// 通知のたびに_stopperReleaseNoticePrefabをInstantiateしてHpStopperReleaseNotice_View.Setupへメッセージを渡す。
// 表示完了までの待機(UniTask.Delay)自体はPlayModeが無いこのプロジェクトのEditModeテストでは検証できないため、
// ここではSubscribeのコールバック内の、最初のawaitより前(同期的に確定する範囲)だけを検証する。
public class FieldCharacter_ParentView_Test
{
    List<Object> _created;

    [SetUp]
    public void SetUp()
    {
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
        _created.Clear();
    }

    // HpStopperReleaseNoticeState.RequestNoticeが要求されると、通知プレハブが生成されメッセージが反映される
    [Test]
    public void Construct_HPストッパー解除通知が要求されるとプレハブが生成されメッセージが反映される()
    {
        var (_, abilityNameUiRoot, hpStopperReleaseNoticeState, _) = CreateView(allyCount: 1, enemyCount: 1);

        hpStopperReleaseNoticeState.RequestNotice("解除された！");

        var noticeViews = abilityNameUiRoot.GetComponentsInChildren<HpStopperReleaseNotice_View>();
        Assert.AreEqual(1, noticeViews.Length, "通知プレハブが1件生成されているはず");

        var messageText = GetPrivateField<TMP_Text>(noticeViews[0], "_messageText");
        Assert.AreEqual("解除された！", messageText.text);
    }

    // 生成された通知は_abilityNameUiRoot配下に、_abilityNameAnchoredPosition(アビリティ名ポップアップと共用)の位置で生成される
    [Test]
    public void Construct_通知は指定位置に_abilityNameUiRoot配下として生成される()
    {
        var (_, abilityNameUiRoot, hpStopperReleaseNoticeState, _) = CreateView(allyCount: 1, enemyCount: 1, anchoredPosition: new Vector2(12, 34));

        hpStopperReleaseNoticeState.RequestNotice("msg");

        var noticeView = abilityNameUiRoot.GetComponentInChildren<HpStopperReleaseNotice_View>();
        Assert.IsNotNull(noticeView);
        Assert.AreSame(abilityNameUiRoot, noticeView.transform.parent);
        Assert.AreEqual(new Vector2(12, 34), ((RectTransform)noticeView.transform).anchoredPosition);
    }

    // アビリティ名ポップアップと異なり、次の通知が来ても前回のインスタンスを破棄しない
    // (HpStopperReleaseNoticeState側のキューが1件ずつしか発火させないため、多重表示防止のための即時破棄は不要)
    [Test]
    public void Construct_連続した通知で前回のインスタンスが破棄されず両方残る()
    {
        var (_, abilityNameUiRoot, hpStopperReleaseNoticeState, _) = CreateView(allyCount: 1, enemyCount: 1);

        hpStopperReleaseNoticeState.RequestNotice("1件目");
        hpStopperReleaseNoticeState.NotifyNoticeFinished(); // 1件目の表示完了(Viewからの通知)を模擬する
        hpStopperReleaseNoticeState.RequestNotice("2件目");

        var noticeViews = abilityNameUiRoot.GetComponentsInChildren<HpStopperReleaseNotice_View>();
        Assert.AreEqual(2, noticeViews.Length, "前回のインスタンスは破棄されず残ったまま、2件目が追加生成されるはず");

        var texts = noticeViews.Select(v => GetPrivateField<TMP_Text>(v, "_messageText").text).OrderBy(t => t).ToList();
        CollectionAssert.AreEqual(new[] { "1件目", "2件目" }, texts);
    }

    // _allySlotPositionsが不足している場合、Construct時点で早期returnしOnNoticeRequestedの購読自体が行われないため、
    // その後RequestNoticeを呼んでも例外は起きずプレハブも生成されない
    [Test]
    public void Construct_スロット数不足で早期returnした場合は通知を要求してもプレハブが生成されない()
    {
        LogAssert.ignoreFailingMessages = true;
        try
        {
            var (_, abilityNameUiRoot, hpStopperReleaseNoticeState, _) = CreateView(allyCount: 1, enemyCount: 1, allySlotCount: 0);

            Assert.DoesNotThrow(() => hpStopperReleaseNoticeState.RequestNotice("msg"));
            Assert.AreEqual(0, abilityNameUiRoot.GetComponentsInChildren<HpStopperReleaseNotice_View>().Length);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    (FieldCharacter_ParentView view, RectTransform abilityNameUiRoot, HpStopperReleaseNoticeState hpStopperReleaseNoticeState, AbilityMotionState abilityMotionState)
        CreateView(int allyCount, int enemyCount, int allySlotCount = -1, int enemySlotCount = -1, Vector2? anchoredPosition = null)
    {
        if (allySlotCount < 0) allySlotCount = allyCount;
        if (enemySlotCount < 0) enemySlotCount = enemyCount;

        var viewObject = Spawn(new GameObject("FieldCharacter_ParentView", typeof(RectTransform)));
        var view = viewObject.AddComponent<FieldCharacter_ParentView>();

        var nodeRoot = Spawn(new GameObject("NodeRoot")).transform;
        var allyPrefab = Spawn(new GameObject("AllyPrefab"));
        var enemyPrefab = Spawn(new GameObject("EnemyPrefab"));

        var abilityNameUiRoot = (RectTransform)Spawn(new GameObject("AbilityNameUiRoot", typeof(RectTransform))).transform;
        var abilityNamePrefab = Spawn(new GameObject("AbilityNamePrefab", typeof(RectTransform)));
        var stopperReleaseNoticePrefab = CreateStopperReleaseNoticePrefab();

        SetPrivateField(view, "_nodeRoot", nodeRoot);
        SetPrivateField(view, "_allyNodePrefab", allyPrefab);
        SetPrivateField(view, "_enemyNodePrefab", enemyPrefab);
        SetPrivateField(view, "_allySlotPositions", Enumerable.Repeat(Vector3.zero, allySlotCount).ToList());
        SetPrivateField(view, "_enemySlotPositions", Enumerable.Repeat(Vector3.zero, enemySlotCount).ToList());
        SetPrivateField(view, "_abilityNameUiRoot", abilityNameUiRoot);
        SetPrivateField(view, "_abilityNameObjectPrefab", abilityNamePrefab);
        SetPrivateField(view, "_abilityNameAnchoredPosition", anchoredPosition ?? Vector2.zero);
        SetPrivateField(view, "_stopperReleaseNoticePrefab", stopperReleaseNoticePrefab);

        var battleMemberManager = CreateBattleMemberManager(allyCount, enemyCount);
        var battleIntroViewModel = new BattleIntro_ViewModel(battleMemberManager, new BattleIntroState());
        var abilityMotionState = new AbilityMotionState();
        var hpStopperReleaseNoticeState = new HpStopperReleaseNoticeState();

        view.Construct(battleIntroViewModel, battleMemberManager, abilityMotionState, hpStopperReleaseNoticeState);

        return (view, abilityNameUiRoot, hpStopperReleaseNoticeState, abilityMotionState);
    }

    BattleMemberManager CreateBattleMemberManager(int allyCount, int enemyCount)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            playerAsset.Name = $"Player{i}";
            Spawn(playerAsset);
            playerPairs.Add(new PlayerDataPositionPair(playerAsset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            enemyAsset.Name = $"Enemy{i}";
            Spawn(enemyAsset);
            enemyPairs.Add(new EnemyDataPositionPair(enemyAsset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        return new BattleMemberManager(battleSetupData);
    }

    GameObject CreateStopperReleaseNoticePrefab()
    {
        var prefabObj = Spawn(new GameObject("HpStopperReleaseNoticeObject", typeof(RectTransform)));

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(prefabObj.transform);
        var text = textObj.AddComponent<TextMeshProUGUI>();

        var view = prefabObj.AddComponent<HpStopperReleaseNotice_View>();
        SetPrivateField(view, "_messageText", text);

        return prefabObj;
    }

    static T GetPrivateField<T>(object target, string fieldName)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        return (T)field.GetValue(target);
    }

    static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        field.SetValue(target, value);
    }

    T Spawn<T>(T obj) where T : Object
    {
        _created.Add(obj);
        return obj;
    }
}
