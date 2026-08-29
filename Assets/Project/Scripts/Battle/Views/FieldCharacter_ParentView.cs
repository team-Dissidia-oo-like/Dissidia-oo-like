using System.Collections.Generic;
using UnityEngine;
using VContainer;

// 戦闘開始時、味方/敵の仮オブジェクトを指定座標にInstantiateするだけの簡易View。
// 出現演出そのもの(アニメーション)は本チケットのスコープ外で、配置が終わり次第即座に完了を通知する。
public class FieldCharacter_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親(3Dフィールド上のTransform)
    [SerializeField] GameObject _allyNodePrefab; // 味方の仮オブジェクト(3Dモデル)
    [SerializeField] GameObject _enemyNodePrefab; // 敵の仮オブジェクト(3Dモデル)
    [SerializeField] List<Vector3> _allySlotPositions; // index 0 = 味方PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)
    [SerializeField] List<Vector3> _enemySlotPositions; // index 0 = 敵PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)

    readonly List<Transform> _enemyTransforms = new();

    // 生成済みの敵オブジェクトのTransform(PartyIndex順)。EnemyStatus_ParentViewが頭上UIの追従先として参照する
    public IReadOnlyList<Transform> EnemyTransforms => _enemyTransforms;

    [Inject]
    public void Construct(BattleIntro_ViewModel viewModel)
    {
        if (_allySlotPositions.Count < viewModel.AllyCount)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: _allySlotPositionsが{_allySlotPositions.Count}件しか設定されていません({viewModel.AllyCount}件必要です)。Inspectorで設定してください。");
            return;
        }
        if (_enemySlotPositions.Count < viewModel.EnemyCount)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: _enemySlotPositionsが{_enemySlotPositions.Count}件しか設定されていません({viewModel.EnemyCount}件必要です)。Inspectorで設定してください。");
            return;
        }

        for (int i = 0; i < viewModel.AllyCount; i++)
        {
            CreateNode(_allyNodePrefab, _allySlotPositions[i]);
        }
        for (int i = 0; i < viewModel.EnemyCount; i++)
        {
            _enemyTransforms.Add(CreateNode(_enemyNodePrefab, _enemySlotPositions[i]));
        }

        viewModel.NotifyIntroFinished();
    }

    Transform CreateNode(GameObject prefab, Vector3 position)
    {
        var instance = Instantiate(prefab, _nodeRoot);
        instance.transform.localPosition = position;
        return instance.transform;
    }
}
