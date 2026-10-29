using UnityEngine;

// 三日月の兜のように、持っているキャラが敵の属性弱点を突くと、行動の直後にもう一度、本人の手番(追加ターン)を得るバフ。
// このアセット自体は中身を持たない目印で、持っているかはStatusEffectManager.HasExtraTurnOnWeaknessが答え、追加ターンの判定と進行はBattleLoopが行う(D-226)
[CreateAssetMenu(fileName = "ExtraTurnOnWeaknessBuffData", menuName = "Scriptable Objects/StatusEffect/ExtraTurnOnWeaknessBuffDataAsset")]
public class ExtraTurnOnWeaknessBuffDataAsset : BuffDataAsset
{
}
