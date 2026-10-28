using UnityEngine;

// 絶対の大魔導士のように、持っているキャラがトラップの付いた敵を攻撃すると、そのトラップを即座に発動させるバフ。
// このアセット自体は中身を持たない目印で、誘発の予約はAbilityExecutorが、発動の要求はTrapExecutorが作る(ticket-324)
[CreateAssetMenu(fileName = "TrapTriggerBuffData", menuName = "Scriptable Objects/StatusEffect/TrapTriggerBuffDataAsset")]
public class TrapTriggerBuffDataAsset : BuffDataAsset
{
}
