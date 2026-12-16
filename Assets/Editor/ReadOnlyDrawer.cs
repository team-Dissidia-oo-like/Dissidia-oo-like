using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(ReadOnlyAttribute))]
public class ReadOnlyDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        // 操作を無効化するグループを開始
        EditorGUI.BeginDisabledGroup(true);

        // 通常通り描画（グレーアウトして表示される）
        EditorGUI.PropertyField(position, property, label, true);

        // 無効化グループを終了
        EditorGUI.EndDisabledGroup();
    }
}