using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

// FieldCharacter_ParentView.Construct()は味方入場→敵出現の演出(PlayIntroAsync)を内部でForgetして開始するが、
// 味方の移動Tween(DOLocalMove)の完了はDOTweenのOnComplete経由でしか通知されず、
// このプロジェクトのEditModeテストはUnityのUpdateループを進行させる仕組み(PlayModeテスト)を持たない。
// そのため、味方が1体以上いる限りPlayAllyEntryAsyncの`await UniTask.WhenAll(moveTasks)`で
// 演出が停止したままとなり、Construct()呼び出し直後の時点では「敵の生成(PlayEnemyEntryAsync以降)」には
// 到達しない。本テストはこの前提の上で、Construct()呼び出し直後に同期的に確定する範囲
// (バリデーション・味方ノードの生成・TryGetTransformの解決・OnMotionRequestedの呼び分け)のみを検証する。
//
// AbilityMotion_ChildView.PlayはAnimatorController未設定のAnimatorに対してPlay()を呼ぶため、
// Console上にWarningが出ることがあるが、Animator.Playは対象StateMachineが無いことをWarningでログするだけで
// 例外は投げない仕様のため、このテスト自体は失敗しない。
public class FieldCharacter_ParentView_Test
{
    List<Object> _created;

    static readonly Vector3 AllySlot0 = new Vector3(-2f, 0f, 0f);
    static readonly Vector3 AllySlot1 = new Vector3(-2f, 0f, 2f);
    static readonly Vector3 EnemySlot0 = new Vector3(2f, 0f, 0f);
    static readonly Vector3 AllyEntryOffset = new Vector3(0f, 0f, -10f);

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

    // 味方スロットがAllyCountに満たない場合、エラーを出して味方ノードを1体も生成しない
    [Test]
    public void Construct_味方スロット不足の場合はエラーを出し味方ノードを生成しない()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var playerB = CreatePlayerAsset("p2", "PlayerB");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0), (playerB, 1) }, new (EnemyDataAsset, int)[0]);

        LogAssert.ignoreFailingMessages = true;
        FieldCharacter_ParentView view;
        try
        {
            (view, _) = BuildView(
                allySlotPositions: new List<Vector3> { AllySlot0 }, // AllyCount(2)に対して1件しかない
                enemySlotPositions: new List<Vector3>(),
                allyPrefab: CreateSimplePrefab("AllyPrefab"),
                battleMemberManager: battleMemberManager,
                abilityMotionState: new AbilityMotionState());
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.AreEqual(0, GetTransformList(view, "_allyTransforms").Count);
    }

    // 敵スロットがEnemyCountに満たない場合も、味方スロットは十分でもエラーを出し味方ノードを1体も生成しない(味方生成ループより前にチェックされるため)
    [Test]
    public void Construct_敵スロット不足の場合は味方スロットが十分でもエラーを出し味方ノードを生成しない()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var enemyA = CreateEnemyAsset("e1", "EnemyA");
        var enemyB = CreateEnemyAsset("e2", "EnemyB");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new[] { (enemyA, 0), (enemyB, 1) });

        LogAssert.ignoreFailingMessages = true;
        FieldCharacter_ParentView view;
        try
        {
            (view, _) = BuildView(
                allySlotPositions: new List<Vector3> { AllySlot0 },
                enemySlotPositions: new List<Vector3> { EnemySlot0 }, // EnemyCount(2)に対して1件しかない
                allyPrefab: CreateSimplePrefab("AllyPrefab"),
                battleMemberManager: battleMemberManager,
                abilityMotionState: new AbilityMotionState());
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.AreEqual(0, GetTransformList(view, "_allyTransforms").Count);
    }

    // スロットが十分な場合、味方ノードはスロット位置から_allyEntryOffset分ずらした開始位置に生成される
    [Test]
    public void Construct_スロットが十分な場合は味方ノードがオフセット分ずらした位置に生成される()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var playerB = CreatePlayerAsset("p2", "PlayerB");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0), (playerB, 1) }, new (EnemyDataAsset, int)[0]);

        var (view, _) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0, AllySlot1 },
            enemySlotPositions: new List<Vector3>(),
            allyPrefab: CreateSimplePrefab("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: new AbilityMotionState());

        var allyTransforms = GetTransformList(view, "_allyTransforms");
        Assert.AreEqual(2, allyTransforms.Count);
        Assert.That(allyTransforms[0].localPosition, Is.EqualTo(AllySlot0 - AllyEntryOffset).Using(Vector3EqualityComparer.Instance));
        Assert.That(allyTransforms[1].localPosition, Is.EqualTo(AllySlot1 - AllyEntryOffset).Using(Vector3EqualityComparer.Instance));
    }

    // 味方が1体以上いる限り、Construct()呼び出し直後の時点では敵ノードはまだ生成されない(カメラズーム完了を待つより前のため)
    [Test]
    public void Construct_スロットが十分な場合でも敵ノードはまだ生成されない()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var enemyA = CreateEnemyAsset("e1", "EnemyA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new[] { (enemyA, 0) });

        var (view, _) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3> { EnemySlot0 },
            allyPrefab: CreateSimplePrefab("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: new AbilityMotionState());

        Assert.AreEqual(0, view.EnemyTransforms.Count);
    }

    // スロット不足で早期returnした場合、abilityMotionState.OnMotionRequestedを購読していないため、
    // その後RequestMotionを呼んでもOnMotionRequested側のエラーログは一切出ない(何も起きない)
    [Test]
    public void Construct_スロット不足で早期returnした場合はその後RequestMotionを呼んでもエラーが出ない()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var playerB = CreatePlayerAsset("p2", "PlayerB");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0), (playerB, 1) }, new (EnemyDataAsset, int)[0]);
        var abilityMotionState = new AbilityMotionState();

        LogAssert.ignoreFailingMessages = true;
        try
        {
            BuildView(
                allySlotPositions: new List<Vector3> { AllySlot0 }, // 不足
                enemySlotPositions: new List<Vector3>(),
                allyPrefab: CreateSimplePrefab("AllyPrefab"),
                battleMemberManager: battleMemberManager,
                abilityMotionState: abilityMotionState);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        // 購読されていなければ、存在しないActorIdを渡してもOnMotionRequested側のエラーログ(未購読なら発生しないはず)は出ない。
        // LogAssert.ignoreFailingMessagesがfalseの状態でエラーログが出た場合、このテスト自体が失敗する
        abilityMotionState.RequestMotion(new AbilityMotionRequest("unknown-actor", "アビリティ", "Attack", new AbilityHit[0]));
    }

    // Player陣営・範囲内のPartyIndexに対しては、対応する味方Transformを解決できる
    [Test]
    public void TryGetTransform_Playerで範囲内のPartyIndexならTransformを返す()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new (EnemyDataAsset, int)[0]);

        var (view, _) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3>(),
            allyPrefab: CreateSimplePrefab("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: new AbilityMotionState());

        var character = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Player);
        var found = view.TryGetTransform(character, out var transform);

        Assert.IsTrue(found);
        Assert.AreSame(GetTransformList(view, "_allyTransforms")[0], transform);
    }

    // 境界値: PartyIndexが配置済みTransform件数ちょうど(範囲外)の場合はfalseを返し、outはnullになる
    [Test]
    public void TryGetTransform_Playerで範囲外のPartyIndexならfalseを返す()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new (EnemyDataAsset, int)[0]);

        var (view, _) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3>(),
            allyPrefab: CreateSimplePrefab("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: new AbilityMotionState());

        // _allyTransformsは1件(index 0)しかないため、PartyIndex=1(Count自体)は境界外
        var outOfRangeCharacter = new CharacterStatus("ghost", "Ghost", null, CharacterTeam.Player, 1f, 1f, 0f, 1) { PartyIndex = 1 };
        var found = view.TryGetTransform(outOfRangeCharacter, out var transform);

        Assert.IsFalse(found);
        Assert.IsNull(transform);
    }

    // Enemy陣営については、_enemyTransformsへ直接配置した場合に範囲内のPartyIndexを解決できる
    // (Construct()直後の時点では敵はまだ生成されないため、リフレクションで配置済みの状態を再現する)
    [Test]
    public void TryGetTransform_Enemyで範囲内のPartyIndexならTransformを返す()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var enemyA = CreateEnemyAsset("e1", "EnemyA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new[] { (enemyA, 0) });

        var (view, _) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3> { EnemySlot0 },
            allyPrefab: CreateSimplePrefab("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: new AbilityMotionState());

        var enemyTransform = Spawn(new GameObject("EnemyNode")).transform;
        GetTransformList(view, "_enemyTransforms").Add(enemyTransform);

        var character = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);
        var found = view.TryGetTransform(character, out var transform);

        Assert.IsTrue(found);
        Assert.AreSame(enemyTransform, transform);
    }

    // Construct()直後の時点では敵はまだ配置されていない(_enemyTransformsが空)ため、Enemy陣営のTryGetTransformは常にfalseになる
    [Test]
    public void TryGetTransform_Enemyがまだ配置されていない場合はfalseを返す()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var enemyA = CreateEnemyAsset("e1", "EnemyA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new[] { (enemyA, 0) });

        var (view, _) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3> { EnemySlot0 },
            allyPrefab: CreateSimplePrefab("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: new AbilityMotionState());

        var character = battleMemberManager.Characters.First(c => c.Team == CharacterTeam.Enemy);
        var found = view.TryGetTransform(character, out var transform);

        Assert.IsFalse(found);
        Assert.IsNull(transform);
    }

    // ActorId・Transform・AbilityMotion_ChildViewがすべて揃っている場合、アビリティ名ポップアップが1件生成され、
    // Setupに渡したアビリティ名がそのままテキストへ反映される
    [Test]
    public void OnMotionRequested_該当アクターが揃っている場合はアビリティ名ポップアップを1件生成する()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new (EnemyDataAsset, int)[0]);
        var abilityMotionState = new AbilityMotionState();

        var (_, abilityNameUiRoot) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3>(),
            allyPrefab: CreateAllyPrefabWithAbilityMotion("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: abilityMotionState);

        abilityMotionState.RequestMotion(new AbilityMotionRequest("p1", "テストアビリティ", "Attack", new AbilityHit[0]));

        Assert.AreEqual(1, abilityNameUiRoot.childCount);
        var nameText = abilityNameUiRoot.GetChild(0).GetComponentInChildren<TMP_Text>();
        Assert.AreEqual("テストアビリティ", nameText.text);
    }

    // ActorIdに対応するCharacterStatusが見つからない場合、エラーを出しポップアップは生成されない
    [Test]
    public void OnMotionRequested_ActorIdに対応するキャラクターが見つからない場合はポップアップを生成しない()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new (EnemyDataAsset, int)[0]);
        var abilityMotionState = new AbilityMotionState();

        var (_, abilityNameUiRoot) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3>(),
            allyPrefab: CreateAllyPrefabWithAbilityMotion("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: abilityMotionState);

        LogAssert.ignoreFailingMessages = true;
        try
        {
            abilityMotionState.RequestMotion(new AbilityMotionRequest("unknown-actor", "テストアビリティ", "Attack", new AbilityHit[0]));
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.AreEqual(0, abilityNameUiRoot.childCount);
    }

    // 対応するTransformが見つからない場合(Enemyがまだ配置されていない等)、エラーを出しポップアップは生成されない
    [Test]
    public void OnMotionRequested_対応するTransformが見つからない場合はポップアップを生成しない()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var enemyA = CreateEnemyAsset("e1", "EnemyA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new[] { (enemyA, 0) });
        var abilityMotionState = new AbilityMotionState();

        var (_, abilityNameUiRoot) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3> { EnemySlot0 },
            allyPrefab: CreateAllyPrefabWithAbilityMotion("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: abilityMotionState);

        LogAssert.ignoreFailingMessages = true;
        try
        {
            // 敵(e1)はConstruct()直後の時点ではまだ_enemyTransformsに配置されていない
            abilityMotionState.RequestMotion(new AbilityMotionRequest("e1", "テストアビリティ", "Attack", new AbilityHit[0]));
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.AreEqual(0, abilityNameUiRoot.childCount);
    }

    // Transform配下にAbilityMotion_ChildViewが見つからない場合、エラーを出しポップアップは生成されない
    [Test]
    public void OnMotionRequested_AbilityMotion_ChildViewが見つからない場合はポップアップを生成しない()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new (EnemyDataAsset, int)[0]);
        var abilityMotionState = new AbilityMotionState();

        var (_, abilityNameUiRoot) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3>(),
            allyPrefab: CreateSimplePrefab("AllyPrefab"), // AbilityMotion_ChildViewを持たない
            battleMemberManager: battleMemberManager,
            abilityMotionState: abilityMotionState);

        LogAssert.ignoreFailingMessages = true;
        try
        {
            abilityMotionState.RequestMotion(new AbilityMotionRequest("p1", "テストアビリティ", "Attack", new AbilityHit[0]));
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.AreEqual(0, abilityNameUiRoot.childCount);
    }

    // 連続してモーション要求が来た場合、_currentAbilityNameInstanceは新しいインスタンスに差し替わり、
    // 最新のアビリティ名が反映される。
    // (EditModeではDestroy()が次フレームまで遅延され実行されないため、旧インスタンス自体の実際の破棄・
    // 表示上の重複解消そのものはこのテストでは検証しない)
    [Test]
    public void OnMotionRequested_連続で発火すると_currentAbilityNameInstanceが新しいインスタンスに差し替わる()
    {
        var playerA = CreatePlayerAsset("p1", "PlayerA");
        var battleMemberManager = CreateBattleMemberManager(new[] { (playerA, 0) }, new (EnemyDataAsset, int)[0]);
        var abilityMotionState = new AbilityMotionState();

        var (view, _) = BuildView(
            allySlotPositions: new List<Vector3> { AllySlot0 },
            enemySlotPositions: new List<Vector3>(),
            allyPrefab: CreateAllyPrefabWithAbilityMotion("AllyPrefab"),
            battleMemberManager: battleMemberManager,
            abilityMotionState: abilityMotionState);

        abilityMotionState.RequestMotion(new AbilityMotionRequest("p1", "1回目のアビリティ", "Attack", new AbilityHit[0]));
        var firstInstance = GetPrivateField(view, "_currentAbilityNameInstance") as GameObject;

        abilityMotionState.RequestMotion(new AbilityMotionRequest("p1", "2回目のアビリティ", "Attack", new AbilityHit[0]));
        var secondInstance = GetPrivateField(view, "_currentAbilityNameInstance") as GameObject;

        Assert.IsNotNull(firstInstance);
        Assert.IsNotNull(secondInstance);
        Assert.AreNotSame(firstInstance, secondInstance);
        Assert.AreEqual("2回目のアビリティ", secondInstance.GetComponentInChildren<TMP_Text>().text);
    }

    // FieldCharacter_ParentViewとその依存を組み立ててConstruct()まで実行する。
    // 敵側のBattleIntroCamera_Viewは(コメントに記載の理由により)実際には呼ばれないため最低限の生成のみ行う
    (FieldCharacter_ParentView view, Transform abilityNameUiRoot) BuildView(
        List<Vector3> allySlotPositions,
        List<Vector3> enemySlotPositions,
        GameObject allyPrefab,
        BattleMemberManager battleMemberManager,
        AbilityMotionState abilityMotionState)
    {
        var introState = new BattleIntroState();
        var viewModel = new BattleIntro_ViewModel(battleMemberManager, introState);
        var introCamera = Spawn(new GameObject("BattleIntroCamera_View")).AddComponent<BattleIntroCamera_View>();

        var viewObject = Spawn(new GameObject("FieldCharacter_ParentView"));
        var view = viewObject.AddComponent<FieldCharacter_ParentView>();

        var nodeRoot = Spawn(new GameObject("NodeRoot")).transform;
        var abilityNameUiRoot = (RectTransform)Spawn(new GameObject("AbilityNameUiRoot", typeof(RectTransform))).transform;
        var enemyPrefab = CreateSimplePrefab("EnemyPrefab");
        var abilityNameObjectPrefab = CreateAbilityNameObjectPrefab();

        SetPrivateField(view, "_nodeRoot", nodeRoot);
        SetPrivateField(view, "_allyNodePrefab", allyPrefab);
        SetPrivateField(view, "_enemyNodePrefab", enemyPrefab);
        SetPrivateField(view, "_allySlotPositions", allySlotPositions);
        SetPrivateField(view, "_enemySlotPositions", enemySlotPositions);
        SetPrivateField(view, "_allyEntryOffset", AllyEntryOffset);
        SetPrivateField(view, "_allyEntryDuration", 1f);
        SetPrivateField(view, "_abilityNameUiRoot", (Transform)abilityNameUiRoot);
        SetPrivateField(view, "_abilityNameObjectPrefab", abilityNameObjectPrefab);
        SetPrivateField(view, "_abilityNameAnchoredPosition", new Vector2(10f, 20f));
        SetPrivateField(view, "_abilityNameDisplaySeconds", 2.5f);

        view.Construct(viewModel, introCamera, battleMemberManager, abilityMotionState);

        return (view, abilityNameUiRoot);
    }

    PlayerDataAsset CreatePlayerAsset(string id, string name)
    {
        var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        asset.Name = name;
        asset.Speed = 10f;
        asset.Attack = 10f;
        asset.Defense = 0f;
        asset.HP = 100;
        SetCharacterAssetId(asset, id);
        _created.Add(asset);
        return asset;
    }

    EnemyDataAsset CreateEnemyAsset(string id, string name)
    {
        var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        asset.Name = name;
        asset.Speed = 10f;
        asset.Attack = 10f;
        asset.Defense = 0f;
        asset.HP = 100;
        SetCharacterAssetId(asset, id);
        _created.Add(asset);
        return asset;
    }

    static void SetCharacterAssetId(CharacterDataAsset asset, string id)
    {
        var field = typeof(CharacterDataAsset).GetField("id", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "private field 'id' が見つかりません(CharacterDataAsset)");
        field.SetValue(asset, id);
    }

    static BattleMemberManager CreateBattleMemberManager((PlayerDataAsset asset, int position)[] players, (EnemyDataAsset asset, int position)[] enemies)
    {
        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(
            players.Select(p => new PlayerDataPositionPair(p.asset, p.position)).ToList(),
            enemies.Select(e => new EnemyDataPositionPair(e.asset, e.position)).ToList());
        return new BattleMemberManager(battleSetupData);
    }

    GameObject CreateSimplePrefab(string name)
    {
        return Spawn(new GameObject(name));
    }

    // AbilityMotion_ChildView(モーション再生の呼び出し口)を持つ味方/敵プレハブを模したオブジェクトを作る。
    // Awake時にGetComponent<Animator>()するため、Animatorも同一GameObjectへ付与する
    GameObject CreateAllyPrefabWithAbilityMotion(string name)
    {
        var prefab = Spawn(new GameObject(name));
        prefab.AddComponent<Animator>();
        prefab.AddComponent<AbilityMotion_ChildView>();
        return prefab;
    }

    GameObject CreateAbilityNameObjectPrefab()
    {
        var prefabObj = Spawn(new GameObject("AbilityNameObject", typeof(RectTransform)));

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(prefabObj.transform);
        var text = textObj.AddComponent<TextMeshProUGUI>();

        var view = prefabObj.AddComponent<AbilityNameObject_View>();
        SetPrivateField(view, "_nameText", (TMP_Text)text);

        return prefabObj;
    }

    static List<Transform> GetTransformList(FieldCharacter_ParentView view, string fieldName)
    {
        var field = typeof(FieldCharacter_ParentView).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません");
        return (List<Transform>)field.GetValue(view);
    }

    static object GetPrivateField(object target, string fieldName)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません({target.GetType().Name})");
        return field.GetValue(target);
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
