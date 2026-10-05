using UnityEngine;

// Inspector上でフィールドをグレーアウトして編集不可にする(描画はEditor/ReadOnlyDrawer.cs)。
// ランタイムのScriptsAssemblyから付与できるよう、Editorフォルダではなくこちらに置く。
public class ReadOnlyAttribute : PropertyAttribute
{
}
