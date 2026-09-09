using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

// 戦闘開始時の味方/敵の出現演出全体をオーケストレーションするView。
// 味方はカメラに映らない座標からスロット位置へスライドインし、敵はBattleIntroCamera_Viewによる
// カメラズームに合わせて出現する。演出が完了したらBattleIntro_ViewModel.NotifyIntroFinished()を呼ぶ。
// また、AbilityMotionState.OnMotionRequestedを購読し、行為者のモーション再生をAbilityMotion_ChildViewへ仲介するほか、
// モーション再生開始と同時にアビリティ名ポップアップ(AbilityNameObject)を表示する。
public class FieldCharacter_ParentView : MonoBehaviour
{
    [SerializeField] Transform _nodeRoot; // 生成した要素の親(3Dフィールド上のTransform)
    [SerializeField] GameObject _allyNodePrefab; // 味方の仮オブジェクト(3Dモデル)
    [SerializeField] GameObject _enemyNodePrefab; // 敵の仮オブジェクト(3Dモデル)
    [SerializeField] List<Vector3> _allySlotPositions; // index 0 = 味方PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)
    [SerializeField] List<Vector3> _enemySlotPositions; // index 0 = 敵PartyIndex最小 … 以降順に対応(_nodeRoot基準のローカル座標)

    [SerializeField] Vector3 _allyEntryOffset; // 味方の入場開始位置(スロット位置からこのオフセット分ずらした、カメラに映らない座標)
    [SerializeField] float _allyEntryDuration = 1f; // 味方がスロット位置へスライドインするのにかける秒数

    [SerializeField] Transform _abilityNameUiRoot; // AbilityNameObjectの生成先Canvas(RectTransform)
    [SerializeField] GameObject _abilityNameObjectPrefab; // アビリティ名ポップアップのプレハブ(AbilityNameObject)
    [SerializeField] Vector2 _abilityNameAnchoredPosition; // AbilityNameObjectの表示位置(_abilityNameUiRoot基準のanchoredPosition)
    [SerializeField] float _abilityNameDisplaySeconds = 2.5f; // AbilityNameObjectを表示し続ける秒数

    readonly List<Transform> _allyTransforms = new();
    readonly List<Transform> _enemyTransforms = new();

    // 生成済みの敵オブジェクトのTransform(PartyIndex順)。EnemyStatus_ParentViewが頭上UIの追従先として参照する
    public IReadOnlyList<Transform> EnemyTransforms => _enemyTransforms;

    BattleIntro_ViewModel _viewModel;
    BattleIntroCamera_View _introCamera;
    BattleMemberManager _battleMemberManager;
    AbilityMotionState _abilityMotionState;
    int _enemyCount;
    Vector3 _firstEnemyWorldPosition; // 敵0番目のワールド座標。カメラの正面向き決定とズーム先の両方で使う
    GameObject _currentAbilityNameInstance; // 表示中のAbilityNameObject。次の表示開始時に残っていれば破棄して重複表示を防ぐ

    [Inject]
    public void Construct(BattleIntro_ViewModel viewModel, BattleIntroCamera_View introCamera, BattleMemberManager battleMemberManager, AbilityMotionState abilityMotionState)
    {
        _viewModel = viewModel;
        _introCamera = introCamera;
        _battleMemberManager = battleMemberManager;
        _abilityMotionState = abilityMotionState;
        _enemyCount = viewModel.EnemyCount;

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

        _firstEnemyWorldPosition = _nodeRoot.TransformPoint(_enemySlotPositions[0]);

        for (int i = 0; i < viewModel.AllyCount; i++)
        {
            _allyTransforms.Add(CreateNode(_allyNodePrefab, _allySlotPositions[i] - _allyEntryOffset));
        }

        PlayIntroAsync().Forget();

        abilityMotionState.OnMotionRequested.Subscribe(OnMotionRequested).AddTo(this);
    }

    // 味方入場→敵出現の順で演出を再生し、完了したらNotifyIntroFinished()を呼ぶ
    async UniTaskVoid PlayIntroAsync()
    {
        await PlayAllyEntryAsync();
        await PlayEnemyEntryAsync();
        _viewModel.NotifyIntroFinished();
    }

    // 味方をカメラに映らない開始位置からスロット位置へ全員並列にスライドインさせる。
    // 移動と同時にジャンプ入場モーションを発火する(モーションの再生完了は待たない)
    async UniTask PlayAllyEntryAsync()
    {
        var moveTasks = new List<UniTask>();

        for (int i = 0; i < _allyTransforms.Count; i++)
        {
            var allyTransform = _allyTransforms[i];

            var entryMotion = allyTransform.GetComponentInChildren<EntryMotion_ChildView>();
            entryMotion?.PlayJumpIn();

            var tcs = new UniTaskCompletionSource();
            allyTransform.DOLocalMove(_allySlotPositions[i], _allyEntryDuration)
                .OnComplete(() => tcs.TrySetResult());
            moveTasks.Add(tcs.Task);
        }

        await UniTask.WhenAll(moveTasks);
    }

    // カメラを敵0番目の方向へ向けてから(以降ズーム中は角度を変えない)、その座標へズームさせて敵を全員出現させ、
    // カメラを引いて咆哮モーションを再生し、最後にカメラを既定位置へ戻す
    async UniTask PlayEnemyEntryAsync()
    {
        _introCamera.FaceEnemy(_firstEnemyWorldPosition);
        await _introCamera.ZoomToEnemyAsync(_firstEnemyWorldPosition);

        for (int i = 0; i < _enemyCount; i++)
        {
            _enemyTransforms.Add(CreateNode(_enemyNodePrefab, _enemySlotPositions[i]));
        }

        await _introCamera.PullBackAsync();

        var roarTasks = _enemyTransforms
            .Select(t => t.GetComponentInChildren<EntryMotion_ChildView>())
            .Where(entryMotion => entryMotion != null)
            .Select(entryMotion => entryMotion.PlayRoarAsync());
        await UniTask.WhenAll(roarTasks);

        await _introCamera.ReturnToDefaultAsync();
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

    Transform CreateNode(GameObject prefab, Vector3 position)
    {
        var instance = Instantiate(prefab, _nodeRoot);
        instance.transform.localPosition = position;
        return instance.transform;
    }
}
