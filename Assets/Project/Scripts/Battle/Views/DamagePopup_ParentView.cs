using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

// AbilityMotionState.OnHit/OnMotionFinishedを購読し、対象キャラクターごとにDamagePopup_Viewを生成する。
// 表示位置は対象キャラクターのフィールド上ワールド座標(FieldCharacter_ParentView.AllyTransforms/EnemyTransforms)を
// 生成する瞬間に1回だけWorldToCanvasUtilityでCanvasのローカル座標に変換して決める(味方・敵とも同じロジック)。
// ポップアップは短命な表示のため、EnemyStatus_ChildViewのような毎フレーム追従は行わない。
// ヒットごとの単発ダメージと終了時の合計ダメージはプレハブ・表示位置を分けて扱う。
public class DamagePopup_ParentView : MonoBehaviour
{
    [SerializeField] RectTransform _canvasRectTransform; // ポップアップの生成先Canvas RootのRectTransform
    [SerializeField] Camera _worldCamera; // ワールド座標→スクリーン座標変換に使うカメラ

    [SerializeField] GameObject _hitDamagePopupPrefab; // 単発ヒットごとのダメージポップアップ(跳ねる演出あり)
    [SerializeField] Vector3 _hitHeadOffset; // 単発ダメージの頭上オフセット
    [SerializeField] float _hitPositionJitterRange = 0.3f; // 単発ダメージの生成位置のX/Yに加えるランダムなブレの範囲(連続ヒットで重ならないように)

    [SerializeField] GameObject _totalDamagePopupPrefab; // 終了時の合計ダメージポップアップ(跳ねる演出なし)
    [SerializeField] Vector3 _totalHeadOffset; // 合計ダメージの頭上オフセット

    FieldCharacter_ParentView _fieldCharacterParentView;
    int _pendingHitCount; // 直近のRequestMotionのヒット数。2以上の場合のみ終了時合計を表示する判定に使う

    [Inject]
    public void Construct(AbilityMotionState abilityMotionState, FieldCharacter_ParentView fieldCharacterParentView)
    {
        _fieldCharacterParentView = fieldCharacterParentView;

        abilityMotionState.OnMotionRequested.Subscribe(r => _pendingHitCount = r.Hits.Count).AddTo(this);
        abilityMotionState.OnHit.Subscribe(OnHit).AddTo(this);
        abilityMotionState.OnMotionFinished.Subscribe(OnMotionFinished).AddTo(this);
    }

    void OnHit(IReadOnlyList<AbilityHitTargetDamage> targetDamages)
    {
        foreach (var targetDamage in targetDamages)
        {
            var jitter = new Vector3(Random.Range(-_hitPositionJitterRange, _hitPositionJitterRange), Random.Range(-_hitPositionJitterRange, _hitPositionJitterRange));
            SpawnPopup(targetDamage.Target, targetDamage.Damage, _hitDamagePopupPrefab, _hitHeadOffset + jitter);
        }
    }

    void OnMotionFinished(IReadOnlyList<AbilityHitTargetDamage> totalByTarget)
    {
        if (_pendingHitCount < 2) return; // 単発は終了時合計を表示しない

        foreach (var targetDamage in totalByTarget)
        {
            SpawnPopup(targetDamage.Target, targetDamage.Damage, _totalDamagePopupPrefab, _totalHeadOffset);
        }
    }

    void SpawnPopup(CharacterStatus target, int damage, GameObject prefab, Vector3 headOffset)
    {
        var transforms = target.Team == CharacterTeam.Enemy ? _fieldCharacterParentView.EnemyTransforms : _fieldCharacterParentView.AllyTransforms;
        if (target.PartyIndex >= transforms.Count)
        {
            Debug.LogError($"{nameof(DamagePopup_ParentView)}: PartyIndex={target.PartyIndex} に対応するTransformがありません。");
            return;
        }

        var localPoint = WorldToCanvasUtility.Convert(transforms[target.PartyIndex].position + headOffset, _worldCamera, _canvasRectTransform);

        var instance = Instantiate(prefab, _canvasRectTransform);
        ((RectTransform)instance.transform).anchoredPosition = localPoint;
        instance.GetComponent<DamagePopup_View>().Setup(damage);
    }
}
