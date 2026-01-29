using UnityEngine;

// 右クリックメニューから作成できるようにする
[CreateAssetMenu(fileName = "NewElement", menuName = "GameData/Element")]
public class Element : ScriptableObject
{
    public string elementName;
    public Color elementColor; // 演出などに使える
    
    // 他にも「弱点属性」などの情報を持たせることも可能
}