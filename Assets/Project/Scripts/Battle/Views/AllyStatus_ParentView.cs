using UnityEngine;
using VContainer;

// AllyStatus_ViewModel.Alliesを元に、味方情報パネル(アイコン+HPバー)を初期化時に1回だけ生成する。
// パーティ構成はバトル中に変化しないため、Turn_ParentViewのような動的な差し替え・アニメーションは不要。
public class AllyStatus_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素を並べる親(縦並びレイアウト)
    [SerializeField] GameObject _nodePrefab; // 1要素分(アイコン+HPバー)のプレハブ

    [Inject]
    public void Construct(AllyStatus_ViewModel viewModel)
    {
        foreach (var ally in viewModel.Allies)
        {
            CreateNode(ally);
        }
    }

    void CreateNode(CharacterStatus ally)
    {
        var instance = Instantiate(_nodePrefab, _nodeRoot);

        var childView = instance.GetComponent<AllyStatus_ChildView>();
        if (childView == null) Debug.LogError($"{_nodePrefab.name} にAllyStatus_ChildViewがアタッチされていません");
        else childView.Setup(ally);
    }
}
