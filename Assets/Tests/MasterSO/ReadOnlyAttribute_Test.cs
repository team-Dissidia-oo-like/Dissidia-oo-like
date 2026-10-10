using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ReadOnlyAttribute_Test
{
    // ReadOnlyAttributeはInspector描画用のPropertyAttributeとして定義されている
    [Test]
    public void ReadOnlyAttribute_IsPropertyAttribute()
    {
        Assert.IsTrue(typeof(UnityEngine.PropertyAttribute).IsAssignableFrom(typeof(ReadOnlyAttribute)));
    }

    // ReadOnlyAttributeはランタイムのScriptsAssemblyに属しており、ビルド対象のDataAssetから参照できる
    [Test]
    public void ReadOnlyAttribute_BelongsToScriptsAssembly()
    {
        Assert.AreEqual("ScriptsAssembly", typeof(ReadOnlyAttribute).Assembly.GetName().Name);
    }

    // ReadOnlyAttributeを移動した後も、Editor側のReadOnlyDrawerがCustomPropertyDrawerとしてこの属性に紐付いている
    [Test]
    public void ReadOnlyDrawer_IsBoundToReadOnlyAttribute()
    {
        var drawerType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("ReadOnlyDrawer", false))
            .FirstOrDefault(t => t != null);
        Assert.IsNotNull(drawerType, "ReadOnlyDrawer型が見つからない");
        Assert.IsTrue(typeof(PropertyDrawer).IsAssignableFrom(drawerType));

        var targetField = typeof(CustomPropertyDrawer)
            .GetField("m_Type", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(targetField, "CustomPropertyDrawer.m_Typeが見つからない(Unityの内部実装変更の可能性)");

        var boundTypes = drawerType.GetCustomAttributes<CustomPropertyDrawer>(false)
            .Select(a => (Type)targetField.GetValue(a))
            .ToList();
        CollectionAssert.Contains(boundTypes, typeof(ReadOnlyAttribute));
    }
}
