using UnityEngine;

// 右クリックメニューから作成できるようにする
[CreateAssetMenu(fileName = "NewAttackType", menuName = "GameData/AttackType")]
public class AttackType : ScriptableObject
{
    public string typeName;
    public Sprite typeImage; // コマンドに表示される画像
    
}