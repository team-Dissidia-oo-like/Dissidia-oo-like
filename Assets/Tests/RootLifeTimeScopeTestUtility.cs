using System.Reflection;
using VContainer.Unity;

// RootLifeTimeScope.Instanceのリフレクション経由での設定・FindParent()の呼び出しは
// RootLifeTimeScope_Test/BattleLifetimeScope_Test/EditLifetimeScope_Testで共通のため、
// このユーティリティに集約する(ticket-171レビュー指摘)。
static class RootLifeTimeScopeTestUtility
{
    public static void SetInstance(RootLifeTimeScope value)
    {
        var property = typeof(RootLifeTimeScope).GetProperty(
            nameof(RootLifeTimeScope.Instance), BindingFlags.Static | BindingFlags.Public);
        property.SetValue(null, value);
    }

    public static LifetimeScope InvokeFindParent(LifetimeScope scope)
    {
        var method = scope.GetType().GetMethod(
            "FindParent", BindingFlags.Instance | BindingFlags.NonPublic);
        return (LifetimeScope)method.Invoke(scope, null);
    }
}
