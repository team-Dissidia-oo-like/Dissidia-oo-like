using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// 各DataAssetのidフィールドがシリアライズ対象であり、OnValidateで採番されることを検証する。
// declaringTypeはidフィールドとOnValidateを宣言している基底クラス、concreteTypeは実際に生成する具象クラス。
public class DataAssetId_Test
{
    static readonly object[] DataAssetTypes =
    {
        new object[] { typeof(AbilityDataAsset), typeof(AbilityDataAsset) },
        new object[] { typeof(AbilityDataAsset), typeof(BuffStealAbilityDataAsset) },
        new object[] { typeof(CharacterDataAsset), typeof(EnemyDataAsset) },
        new object[] { typeof(CharacterDataAsset), typeof(PlayerDataAsset) },
        new object[] { typeof(MissionDataAsset), typeof(MissionDataAsset) },
        new object[] { typeof(SpecialParameterDataAsset), typeof(SpecialParameterDataAsset) },
        new object[] { typeof(StatusEffectDataAsset), typeof(BuffDataAsset) },
        new object[] { typeof(StatusEffectDataAsset), typeof(DebuffDataAsset) },
    };

    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    ScriptableObject _created;
    ScriptableObject _created2;

    [TearDown]
    public void TearDown()
    {
        if (_created != null) Object.DestroyImmediate(_created);
        if (_created2 != null) Object.DestroyImmediate(_created2);
        _created = null;
        _created2 = null;
    }

    // idフィールドに[SerializeField]が付いている
    [TestCaseSource(nameof(DataAssetTypes))]
    public void IdField_HasSerializeFieldAttribute(Type declaringType, Type concreteType)
    {
        var field = GetIdField(declaringType);

        Assert.IsNotNull(field.GetCustomAttribute<SerializeField>());
    }

    // idフィールドにはInspector表示用のReadOnlyAttribute(PropertyAttribute派生)が付いている
    [TestCaseSource(nameof(DataAssetTypes))]
    public void IdField_HasReadOnlyAttribute(Type declaringType, Type concreteType)
    {
        var field = GetIdField(declaringType);

        Assert.IsNotNull(field.GetCustomAttribute<ReadOnlyAttribute>());
    }

    // UnityのシリアライザからidがSerializedPropertyとして見え、設定した値を読み出せる
    [TestCaseSource(nameof(DataAssetTypes))]
    public void SerializedObject_ExposesIdProperty(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        SetId(declaringType, _created, "serialized-id");

        var property = new SerializedObject(_created).FindProperty("id");

        Assert.IsNotNull(property);
        Assert.AreEqual("serialized-id", property.stringValue);
    }

    // Instantiate(シリアライズ経由の複製)をしてもIdが引き継がれる
    [TestCaseSource(nameof(DataAssetTypes))]
    public void Instantiate_CopiesId(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        SetId(declaringType, _created, "copied-id");

        _created2 = Object.Instantiate(_created);

        Assert.AreEqual("copied-id", GetId(_created2));
    }

    // JSONへのシリアライズ→別インスタンスへのデシリアライズでIdが復元される
    [TestCaseSource(nameof(DataAssetTypes))]
    public void JsonRoundTrip_RestoresId(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        SetId(declaringType, _created, "json-id");
        var json = EditorJsonUtility.ToJson(_created);

        _created2 = Create(concreteType);
        EditorJsonUtility.FromJsonOverwrite(json, _created2);

        Assert.AreEqual("json-id", GetId(_created2));
    }

    // idがnullの状態でOnValidateが走ると、Guid形式のIdが採番される
    [TestCaseSource(nameof(DataAssetTypes))]
    public void OnValidate_NullId_AssignsGuid(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        SetId(declaringType, _created, null);

        InvokeOnValidate(declaringType, _created);

        Assert.IsTrue(Guid.TryParse(GetId(_created), out _), $"Guidとして解釈できない: '{GetId(_created)}'");
    }

    // idが空文字の状態でOnValidateが走ると、Guid形式のIdが採番される
    [TestCaseSource(nameof(DataAssetTypes))]
    public void OnValidate_EmptyId_AssignsGuid(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        SetId(declaringType, _created, "");

        InvokeOnValidate(declaringType, _created);

        Assert.IsTrue(Guid.TryParse(GetId(_created), out _), $"Guidとして解釈できない: '{GetId(_created)}'");
    }

    // 既にIdが設定されている場合、OnValidateが走ってもIdは上書きされない
    [TestCaseSource(nameof(DataAssetTypes))]
    public void OnValidate_ExistingId_KeepsId(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        SetId(declaringType, _created, "existing-id");

        InvokeOnValidate(declaringType, _created);

        Assert.AreEqual("existing-id", GetId(_created));
    }

    // 採番後にOnValidateを再度呼んでもIdは変わらない(べき等)
    [TestCaseSource(nameof(DataAssetTypes))]
    public void OnValidate_CalledTwice_KeepsFirstAssignedId(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        SetId(declaringType, _created, null);
        InvokeOnValidate(declaringType, _created);
        var first = GetId(_created);

        InvokeOnValidate(declaringType, _created);

        Assert.AreEqual(first, GetId(_created));
    }

    // 別々のインスタンスで採番されたIdは互いに異なる
    [TestCaseSource(nameof(DataAssetTypes))]
    public void OnValidate_TwoInstances_AssignDifferentIds(Type declaringType, Type concreteType)
    {
        _created = Create(concreteType);
        _created2 = Create(concreteType);
        SetId(declaringType, _created, null);
        SetId(declaringType, _created2, null);

        InvokeOnValidate(declaringType, _created);
        InvokeOnValidate(declaringType, _created2);

        Assert.AreNotEqual(GetId(_created), GetId(_created2));
    }

    static ScriptableObject Create(Type concreteType) => ScriptableObject.CreateInstance(concreteType);

    static FieldInfo GetIdField(Type declaringType)
    {
        var field = declaringType.GetField("id", PrivateInstance);
        Assert.IsNotNull(field, $"{declaringType.Name}にidフィールドが見つからない");
        return field;
    }

    static void SetId(Type declaringType, ScriptableObject asset, string value)
        => GetIdField(declaringType).SetValue(asset, value);

    static void InvokeOnValidate(Type declaringType, ScriptableObject asset)
    {
        var method = declaringType.GetMethod("OnValidate", PrivateInstance);
        Assert.IsNotNull(method, $"{declaringType.Name}にOnValidateが見つからない");
        method.Invoke(asset, null);
    }

    // 公開APIのIdプロパティ経由で読む
    static string GetId(ScriptableObject asset) => asset switch
    {
        AbilityDataAsset a => a.Id,
        CharacterDataAsset c => c.Id,
        MissionDataAsset m => m.Id,
        SpecialParameterDataAsset s => s.Id,
        StatusEffectDataAsset e => e.Id,
        _ => throw new ArgumentException($"未対応の型: {asset.GetType().Name}"),
    };
}
