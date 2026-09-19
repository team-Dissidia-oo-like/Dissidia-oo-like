using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using VContainer;

// 戦闘開始時、味方/敵の仮オブジェクトを指定座標にInstantiateするだけの簡易View。
// 出現演出そのもの(アニメーション)は本チケットのスコープ外で、配置が終わり次第即座に完了を通知する。
// また、AbilityMotionState.OnMotionRequestedを購読し、行為者のモーション再生をAbilityMotion_ChildViewへ仲介するほか、
// モーション再生開始と同時にアビリティ名ポップアップ(AbilityNameObject)を表示する。
public class FieldCharacter_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親(3Dフィールド上のTransform)
    [SerializeField] GameObject _allyNodePrefab; // 味方の仮オブジェクト(3Dモデル)
    [SerializeField] GameObject _enemyNodePrefab; // 敵の仮オブジェクト(3Dモデル)
    [SerializeField] List<Vector3> _allySlotPositions; // index 0 = 味方PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)
    [SerializeField] List<Vector3> _enemySlotPositions; // index 0 = 敵PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)

    [SerializeField] Transform _abilityNameUiRoot; // AbilityNameObjectの生成先Canvas(RectTransform)
    [SerializeField] GameObject _abilityNameObjectPrefab; // アビリティ名ポップアップのプレハブ(AbilityNameObject)
    [SerializeField] Vector2 _abilityNameAnchoredPosition; // AbilityNameObjectの表示位置(_abilityNameUiRoot基準のanchoredPosition)
    [SerializeField] float _abilityNameDisplaySeconds = 2.5f; // AbilityNameObjectを表示し続ける秒数

    [SerializeField] GameObject _stopperReleaseNoticePrefab; // HPストッパー解除通知のプレハブ(HpStopperReleaseNoticeObject)。表示先・表示位置はアビリティ名ポップアップと共用する
    [SerializeField] float _stopperReleaseNoticeSeconds = 4.5f; // HPストッパー解除通知を表示し続ける秒数
    [SerializeField] float _stopperReleaseNoticeGapSeconds = 1f; // 複数体同時解除時、1件の通知が消えてから次が表示されるまでの間隔

    readonly List<Transform> _allyTransforms = new();
    readonly List<Transform> _enemyTransforms = new();

    // 生成済みの敵オブジェクトのTransform(PartyIndex順)。EnemyStatus_ParentViewが頭上UIの追従先として参照する
    public IReadOnlyList<Transform> EnemyTransforms => _enemyTransforms;

    BattleMemberManager _battleMemberManager;
    AbilityMotionState _abilityMotionState;
    HpStopperReleaseNoticeState _hpStopperReleaseNoticeState;
    GameObject _currentAbilityNameInstance; // 表示中のAbilityNameObject。次の表示開始時に残っていれば破棄して重複表示を防ぐ

    [Inject]
    public void Construct(BattleIntro_ViewModel viewModel, BattleMemberManager battleMemberManager, AbilityMotionState abilityMotionState, HpStopperReleaseNoticeState hpStopperReleaseNoticeState)
    {
        _battleMemberManager = battleMemberManager;
        _abilityMotionState = abilityMotionState;
        _hpStopperReleaseNoticeState = hpStopperReleaseNoticeState;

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
            _allyTransforms.Add(CreateNode(_allyNodePrefab, _allySlotPositions[i]));
        }
        for (int i = 0; i < viewModel.EnemyCount; i++)
        {
            _enemyTransforms.Add(CreateNode(_enemyNodePrefab, _enemySlotPositions[i]));
        }

        viewModel.NotifyIntroFinished();

        abilityMotionState.OnMotionRequested.Subscribe(OnMotionRequested).AddTo(this);
        hpStopperReleaseNoticeState.OnNoticeRequested.Subscribe(message => ShowStopperReleaseNoticeAsync(message).Forget()).AddTo(this);
    }

    // ActorIdから行為者のTeam/PartyIndexを引き、対応するModel子オブジェクトのAbilityMotion_ChildViewへ再生を委ねる
    void OnMotionRequested(AbilityMotionRequest request)
    {
        var actor = _battleMemberManager.Characters.FirstOrDefault(c => c.Id == request.ActorId);
        if (actor == null)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: ActorId={request.ActorId} に対応するCharacterStatusが見つかりません。");
            return;
        }

        if (!TryGetTransform(actor, out var actorTransform))
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: PartyIndex={actor.PartyIndex} に対応するTransformがありません。");
            return;
        }

        var motionChildView = actorTransform.GetComponentInChildren<AbilityMotion_ChildView>();
        if (motionChildView == null)
        {
            Debug.LogError($"{nameof(FieldCharacter_ParentView)}: {actorTransform.name} 配下に{nameof(AbilityMotion_ChildView)}が見つかりません。");
            return;
        }

        motionChildView.Play(_abilityMotionState, request.MotionStateName);

        ShowAbilityNameAsync(request.AbilityName).Forget();
    }

    // CharacterStatusのTeam/PartyIndexから、対応する配置済みTransformを解決する
    public bool TryGetTransform(CharacterStatus character, out Transform transform)
    {
        var slotTransforms = character.Team == CharacterTeam.Enemy ? _enemyTransforms : _allyTransforms;
        if (character.PartyIndex >= slotTransforms.Count)
        {
            transform = null;
            return false;
        }

        transform = slotTransforms[character.PartyIndex];
        return true;
    }

    // アビリティ名ポップアップを表示し、_abilityNameDisplaySeconds秒後に破棄する。
    // 表示中に次のアビリティが実行された場合、前回のインスタンスが残ったまま重複表示されないよう即座に破棄してから表示し直す
    async UniTaskVoid ShowAbilityNameAsync(string abilityName)
    {
        if (_currentAbilityNameInstance != null)
        {
            Destroy(_currentAbilityNameInstance);
        }

        var instance = Instantiate(_abilityNameObjectPrefab, _abilityNameUiRoot);
        _currentAbilityNameInstance = instance;
        ((RectTransform)instance.transform).anchoredPosition = _abilityNameAnchoredPosition;
        instance.GetComponent<AbilityNameObject_View>().Setup(abilityName);

        await UniTask.Delay(TimeSpan.FromSeconds(_abilityNameDisplaySeconds));

        if (instance != null)
        {
            Destroy(instance);
            if (_currentAbilityNameInstance == instance)
            {
                _currentAbilityNameInstance = null;
            }
        }
    }

    // HPストッパー解除時の通知メッセージを表示する。表示先・表示位置はアビリティ名ポップアップと共用するが、
    // キュー側(HpStopperReleaseNoticeState)がNotifyNoticeFinishedを返すまで次のメッセージを発火しないため、
    // ShowAbilityNameAsyncと異なり多重起動を防ぐための即時破棄処理は不要
    async UniTaskVoid ShowStopperReleaseNoticeAsync(string message)
    {
        var instance = Instantiate(_stopperReleaseNoticePrefab, _abilityNameUiRoot);
        ((RectTransform)instance.transform).anchoredPosition = _abilityNameAnchoredPosition;
        instance.GetComponent<HpStopperReleaseNotice_View>().Setup(message);

        await UniTask.Delay(TimeSpan.FromSeconds(_stopperReleaseNoticeSeconds));
        Destroy(instance);

        // 複数体同時解除時、次のメッセージが表示され始めるまでに間を作る
        await UniTask.Delay(TimeSpan.FromSeconds(_stopperReleaseNoticeGapSeconds));

        _hpStopperReleaseNoticeState.NotifyNoticeFinished();
    }

    Transform CreateNode(GameObject prefab, Vector3 position)
    {
        var instance = Instantiate(prefab, _nodeRoot);
        instance.transform.localPosition = position;
        return instance.transform;
    }
}
