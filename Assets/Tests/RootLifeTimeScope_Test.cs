using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// RootLifeTimeScope.Awake()は「シーン内にRootLifeTimeScopeが複数存在する場合、
// 2つ目以降は自身を破棄する」重複防止ガードと、staticなInstanceへの参照セットを行う(ticket-171)。
// Configure()はRegisterComponentInHierarchy等のシーン内コンポーネント検索を伴わず、
// ParentもVContainerSettings.Instanceが常にnull(Application.isPlaying=falseのため)である
// EditModeテストでは必ずnullとなりスタンドアロンのコンテナとしてBuildされる。
// またRegisterEntryPointされているCharacterDatabase等(IAsyncStartable)もBuild時に
// インスタンス化されるだけでStartAsync自体はPlayerLoopへ積まれるのみで実行されないため、
// Addressablesへのアクセスは発生しない。以上より、実際にAwake()を発火させても
// シーン構築やアセット読込みを伴わずに完結すると判断し、実際のAwake()を通してテストする。
//
// なお、Awake()内のDontDestroyOnLoad(gameObject)によるシーン跨ぎ永続化そのものは、
// Play Mode専用のシーン遷移永続化機構でありPlayer Loopが回らないEditModeテストでは
// 信頼できる検証ができないため対象外とする。
public class RootLifeTimeScope_Test
{
    List<GameObject> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<GameObject>();
        // staticなInstanceは前のテストの実行順に依存させないよう、必ずnullから開始する
        SetInstance(null);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var go in _created)
        {
            if (go != null)
            {
                Object.DestroyImmediate(go);
            }
        }
        _created.Clear();
        // 他のテストへ影響しないよう、staticなInstanceを必ずnullに戻す
        SetInstance(null);
    }

    // 唯一のインスタンスがAwakeすると、staticなInstanceに自身がセットされる
    [Test]
    public void Awake_唯一のインスタンスならInstanceに自身がセットされる()
    {
        var scope = CreateAndAwake("Root");

        Assert.AreSame(scope, RootLifeTimeScope.Instance);
    }

    // シーン読込み直後の1フレームのように2つ目のインスタンスがAwakeすると、
    // 2つ目自身のGameObjectが破棄される(FindObjectsByTypeのカウントは自身を含め2になる)
    [Test]
    public void Awake_2つ目のインスタンスは自身が破棄される()
    {
        CreateAndAwake("Root1");
        var second = CreateAndAwake("Root2");

        Assert.IsTrue(second == null, "2つ目のRootLifeTimeScopeは自壊しているはず");
    }

    // 2つ目(重複)のインスタンスがAwakeで自壊しても、既存のInstanceは上書きされず最初のインスタンスのまま
    [Test]
    public void Awake_2つ目のインスタンスがAwakeしてもInstanceは最初のインスタンスのまま()
    {
        var first = CreateAndAwake("Root1");
        CreateAndAwake("Root2");

        Assert.AreSame(first, RootLifeTimeScope.Instance);
    }

    // GameObjectをアクティブな状態で生成しAddComponentすることで、
    // RootLifeTimeScope.Awake()を同期的に発火させる
    RootLifeTimeScope CreateAndAwake(string name)
    {
        var go = new GameObject(name);
        _created.Add(go);
        return go.AddComponent<RootLifeTimeScope>();
    }

    static void SetInstance(RootLifeTimeScope value)
    {
        var property = typeof(RootLifeTimeScope).GetProperty(
            nameof(RootLifeTimeScope.Instance), BindingFlags.Static | BindingFlags.Public);
        property.SetValue(null, value);
    }
}
