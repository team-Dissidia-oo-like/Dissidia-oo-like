using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using VContainer.Unity;

// EditLifetimeScope.FindParent()はRootLifeTimeScope.Instanceをそのまま返すだけの
// オーバーライドである(ticket-171)。FindParent()はprotectedのためリフレクションで直接呼び出す。
// GameObjectを非アクティブなまま扱うことで、LifetimeScope.Awake()
// (ひいてはConfigure()によるDIコンテナ構築や、RegisterComponentInHierarchyによる
// EditMenu_ParentView等のシーン内コンポーネント検索)を一切発火させずにFindParent()単体の
// 戻り値のみを検証する(BattleLifetimeScope_Testと同じ方針。詳細はそちらのコメント参照)。
public class EditLifetimeScope_Test
{
    GameObject _rootGo;
    RootLifeTimeScope _rootScope;
    GameObject _editGo;
    EditLifetimeScope _editScope;

    [SetUp]
    public void SetUp()
    {
        SetInstance(null);

        // RootLifeTimeScope.Instanceに設定する「入れ物」として使うだけなので、
        // 非アクティブのままAwake()を一切発火させずに生成する
        _rootGo = new GameObject("Root");
        _rootGo.SetActive(false);
        _rootScope = _rootGo.AddComponent<RootLifeTimeScope>();

        // EditLifetimeScope側もAwake()を発火させずFindParent()だけをリフレクションで呼ぶため非アクティブのまま
        _editGo = new GameObject("Edit");
        _editGo.SetActive(false);
        _editScope = _editGo.AddComponent<EditLifetimeScope>();
    }

    [TearDown]
    public void TearDown()
    {
        if (_editGo != null) Object.DestroyImmediate(_editGo);
        if (_rootGo != null) Object.DestroyImmediate(_rootGo);
        SetInstance(null);
    }

    // RootLifeTimeScope.Instanceが未設定(null)の場合、FindParent()はnullを返す
    // (LifetimeScope.GetRuntimeParent側で既存のparentReferenceによる型検索へフォールバックする)
    [Test]
    public void FindParent_Instance未設定ならnullを返す()
    {
        Assert.IsNull(InvokeFindParent(_editScope));
    }

    // RootLifeTimeScope.Instanceが設定済みの場合、FindParent()はその参照をそのまま返す
    [Test]
    public void FindParent_Instance設定済みならその参照を返す()
    {
        SetInstance(_rootScope);

        Assert.AreSame(_rootScope, InvokeFindParent(_editScope));
    }

    static LifetimeScope InvokeFindParent(LifetimeScope scope)
    {
        var method = typeof(EditLifetimeScope).GetMethod(
            "FindParent", BindingFlags.Instance | BindingFlags.NonPublic);
        return (LifetimeScope)method.Invoke(scope, null);
    }

    static void SetInstance(RootLifeTimeScope value)
    {
        var property = typeof(RootLifeTimeScope).GetProperty(
            nameof(RootLifeTimeScope.Instance), BindingFlags.Static | BindingFlags.Public);
        property.SetValue(null, value);
    }
}
