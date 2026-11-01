using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// RootLifeTimeScope.Awake()は重複防止ガードとInstanceのセットをTryClaimInstance()に委ね、
// falseなら自身を破棄する(ticket-171)。EditModeテストではAddComponentしてもAwake()が呼ばれず、
// Awake()内のDontDestroyOnLoadは例外になりDestroyも効かないため、Awake()は通さず
// TryClaimInstance()を直接呼んでガードとInstanceのセットを検証する(ticket-351)。
// Awake()内のDontDestroyOnLoadによるシーン跨ぎ永続化そのものは、
// Play Mode専用の機構でEditModeテストでは検証できないため対象外とする。
public class RootLifeTimeScope_Test
{
    List<GameObject> _created;

    [SetUp]
    public void SetUp()
    {
        _created = new List<GameObject>();
        // staticなInstanceは前のテストの実行順に依存させないよう、必ずnullから開始する
        RootLifeTimeScopeTestUtility.SetInstance(null);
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
        RootLifeTimeScopeTestUtility.SetInstance(null);
    }

    // 唯一のインスタンスがTryClaimInstanceすると、trueが返りstaticなInstanceに自身がセットされる
    [Test]
    public void TryClaimInstance_唯一のインスタンスならtrueを返しInstanceに自身がセットされる()
    {
        var scope = Create("Root");

        Assert.IsTrue(scope.TryClaimInstance());
        Assert.AreSame(scope, RootLifeTimeScope.Instance);
    }

    // シーン内に別のインスタンスが既に存在する場合、TryClaimInstanceはfalseを返す
    [Test]
    public void TryClaimInstance_別のインスタンスが存在するならfalseを返す()
    {
        Create("Root1");
        var second = Create("Root2");

        Assert.IsFalse(second.TryClaimInstance());
    }

    // 重複側のTryClaimInstanceがfalseでも、既存のInstanceは上書きされず最初のインスタンスのまま
    [Test]
    public void TryClaimInstance_別のインスタンスが存在してもInstanceは上書きされない()
    {
        var first = Create("Root1");
        first.TryClaimInstance();
        var second = Create("Root2");

        second.TryClaimInstance();

        Assert.AreSame(first, RootLifeTimeScope.Instance);
    }

    // GameObjectにAddComponentしてRootLifeTimeScopeを生成する(EditModeではAwake()は呼ばれない)
    RootLifeTimeScope Create(string name)
    {
        var go = new GameObject(name);
        _created.Add(go);
        return go.AddComponent<RootLifeTimeScope>();
    }

}
