using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using R3;
using VContainer;

// アビリティリストを、BattleMenu_ViewModelの値に合わせて表示/非表示(Instantiate/Destroy)する。
// 要素数は「0件(非表示)」⇔「actor.Abilities.Count件(表示)」の2値でしか切り替わらない前提のため、
// 表示演出(スライドイン)/非表示演出(スライドアウト)のどちらかとして扱う。等速で動き、目的地に着いたら停止する。
// 非表示演出では、選択されたアビリティだけその場に残り、それ以外は即座にスライドアウトする。
// 選択されたアビリティも、一定時間経過後に同じようにスライドアウトする。
// 選択状態(SetSelected)はEdit側と同様、ParentViewが一元管理する。
// ターゲットカーソル(_enemyTargetCursor)は、フィールド上の選択中の敵オブジェクトの位置に重ねて表示する。
// アビリティリストのように候補ごとに複数生成する一覧ではなく、シーンにあらかじめ1つだけ配置しておいたインスタンスを
// SetActiveで表示/非表示し、選択が変わるたびにMoveToで位置を合わせ直すだけにする(継続追従はしない)。
// 表示可否はアビリティリストのスライドインアニメーションが完了しているか否かで判定し(スライドアウト中・完了前は非表示)、
// IsSelectingAlly(State B)であっても非表示にはしない。
// 味方ターゲット選択(SingleAlly)に対応する表示は今回未実装。
// 詳細説明の吹き出し(_abilityDetailWindow)もターゲットカーソルと同様にシーンへ1つだけ配置し、
// IsShowingAbilityDetailとスライドイン完了の両方を満たす間だけ、選択中のアビリティパネルの横に表示する。
// 内容が変化しているアビリティ(AbilitySelectElement.IsEnhanced)のパネルは、スライドイン完了後にY軸回転で裏返し、
// 90°の時点で変化用プレハブ(_enhancedAbilityElementPrefab)のパネルに差し替えて変化後の表示名で出す。
// 裏返しの途中で非表示演出が始まったら、裏返しを終わりまで飛ばしてから退場させる。
// バフ・デバフの確認中(IsInspectingStatus)は、表示中のパネルを表示演出と同じ_slideOffsetだけ右へ退け、終わったら元の位置へ戻す。
// 退ける前に、表示演出・裏返しの途中なら終わりまで飛ばす(退けている間にパネルが差し替わって戻し損ねないように)。
public class BattleMenu_ParentView : MonoBehaviour
{
    [SerializeField] Transform _abilityListRoot;
    [SerializeField] GameObject _abilityElementPrefab;
    [SerializeField] List<Vector2> _abilityPositions;
    [SerializeField] Vector2 _slideOffset; // 表示/非表示演出で、本来位置からどれだけずらした位置を開始/終了地点にするか
    [SerializeField] float _showDuration;
    [SerializeField] float _hideDuration;
    [SerializeField] float _selectedAbilityHideDelay; // 選択されたアビリティが、残り続けてからスライドアウトを始めるまでの待機時間(秒)
    [SerializeField] float _inspectSlideDuration = 0.15f; // バフ・デバフの確認中にパネルを右へ退ける/戻すのにかける秒数

    [SerializeField] GameObject _enhancedAbilityElementPrefab; // 内容が変化しているアビリティを裏返した後に出す変化用パネルのプレハブ(AbilitySelectEnhancedObject)
    [SerializeField] float _flipDelay = 0.2f; // スライドイン完了から裏返し始めるまでの待機時間(秒)
    [SerializeField] float _flipDuration = 0.4f; // 裏返しにかける秒数。前半で元のパネルを90°まで閉じ、後半で変化用パネルを開く

    [SerializeField] float _listShownSeDelay; // 一覧が出てくるSEを、一覧の生成(スライドイン開始)から何秒ずらして鳴らすか。マイナスは0と同じ
    [SerializeField] float _enhancedSeDelay; // アビリティ変化のSEを、裏返しの開始から何秒ずらして鳴らすか。マイナスなら裏返しより先に鳴る(スライドイン完了までが限度)

    [SerializeField] Target_ChildView _enemyTargetCursor; // シーンにあらかじめ1つだけ配置しておいたターゲットカーソル(Instantiate/Destroyはしない)
    [SerializeField] RectTransform _canvasRectTransform; // ターゲットカーソルの位置計算に使うCanvasのRectTransform
    [SerializeField] Camera _worldCamera; // ワールド→スクリーン座標変換に使うカメラ
    [SerializeField] Vector3 _enemyTargetHeadOffset; // 敵オブジェクトのワールド座標からのオフセット

    [SerializeField] AbilityDetail_ChildView _abilityDetailWindow; // シーンにあらかじめ1つだけ配置しておいた詳細説明の吹き出し(Instantiate/Destroyはしない)。どのUIよりも上に出すため、SortOrderの高い専用Canvasに置く
    [SerializeField] Vector2 _abilityDetailOffset; // 選択中のアビリティパネルの位置から、吹き出しのpivot(しっぽの付け根)をどれだけずらすか

    BattleMenu_ViewModel _viewModel;
    FieldCharacter_ParentView _fieldCharacterParentView;
    ISoundPlayer _soundPlayer;

    readonly List<AbilitySelect_ChildView> _abilityInstances = new();

    // 進行中の表示演出(スライドイン)。確認中にパネルを退ける前に終わりまで飛ばすために持つ
    Sequence _showSequence;

    // 進行中の裏返し演出。非表示演出の開始時に終わりまで飛ばすために持つ
    readonly List<Sequence> _flipSequences = new();

    // 一覧が出てくるSEを鳴らす待ち。鳴る前に一覧が退場・退避するときは鳴らさずに止める
    Tween _listShownSoundDelay;

    // 裏返しの開始に合わせてSEを鳴らす待ち。裏返しを終わりまで飛ばすときは鳴らさずに止める
    Tween _flipSoundDelay;

    // trueになるのはスライドインアニメーション完了時のみ。スライドアウト開始時に即falseへ戻す
    bool _isAbilityMenuAnimationFinished;

    [Inject]
    public void Construct(BattleMenu_ViewModel viewModel, FieldCharacter_ParentView fieldCharacterParentView, ISoundPlayer soundPlayer)
    {
        _viewModel = viewModel;
        _fieldCharacterParentView = fieldCharacterParentView;
        _soundPlayer = soundPlayer;

        _viewModel.AbilitySelectElements.Subscribe(UpdateAbilityElements).AddTo(this);

        _viewModel.AbilityCursorIndex.Subscribe(_ =>
        {
            UpdateSelection();
            UpdateAbilityDetail();
        }).AddTo(this);
        _viewModel.IsShowingAbilityDetail.Subscribe(_ => UpdateAbilityDetail()).AddTo(this);
        _viewModel.IsInspectingStatus.Subscribe(SlideForInspection).AddTo(this);

        _viewModel.EnemyTargetSelectElements.Subscribe(_ => UpdateEnemyTargetCursor()).AddTo(this);
        _viewModel.EnemyTargetCursorIndex.Subscribe(_ => UpdateEnemyTargetCursor()).AddTo(this);
    }

    // 差分更新のたびに選択中の要素が入れ替わっている可能性があるため、前回の選択を個別に追跡せず毎回全項目を塗り直す
    void UpdateSelection()
    {
        int abilityIndex = _viewModel.AbilityCursorIndex.CurrentValue;
        for (int i = 0; i < _abilityInstances.Count; i++)
        {
            _abilityInstances[i].SetSelected(i == abilityIndex);
        }
    }

    void UpdateAbilityElements(List<AbilitySelectElement> elements)
    {
        if (elements.Count == 0)
        {
            HideAbilityElements();
            return;
        }

        if (_abilityInstances.Count == 0)
        {
            ShowAbilityElements(elements);
            return;
        }

        // 表示中に要素の中身だけが変わるケース(0件を経由しない更新)は現状発生しない想定のため、演出無しで塗り直すだけに留める
        for (int i = 0; i < elements.Count && i < _abilityInstances.Count; i++)
        {
            _abilityInstances[i].Setup(elements[i], _abilityInstances[i].IsShowingEnhancedName);
        }
        UpdateSelection();
    }

    void ShowAbilityElements(List<AbilitySelectElement> elements)
    {
        _listShownSoundDelay = PlaySeAfter(_listShownSeDelay, SeId.AbilityListShown);

        var sequence = DOTween.Sequence();
        _showSequence = sequence;

        for (int i = 0; i < elements.Count; i++)
        {
            var instance = CreateAbilityChildView();
            instance.Setup(elements[i]);
            _abilityInstances.Add(instance);

            if (i >= _abilityPositions.Count) continue;

            var targetPosition = _abilityPositions[i];
            instance.RectTransform.anchoredPosition = targetPosition + _slideOffset;

            sequence.Join(instance.RectTransform.DOAnchorPos(targetPosition, _showDuration).SetEase(Ease.Linear));
        }

        sequence.OnComplete(() =>
        {
            _isAbilityMenuAnimationFinished = true;
            UpdateEnemyTargetCursor();
            UpdateAbilityDetail();
            FlipEnhancedElements(elements);
        });

        UpdateSelection();
    }

    // 内容が変化しているアビリティのパネルを、_flipDelay秒待ってから裏返す。全パネル同時に回すので、SEは枚数によらず1回だけ鳴らす
    void FlipEnhancedElements(List<AbilitySelectElement> elements)
    {
        for (int i = 0; i < elements.Count && i < _abilityInstances.Count; i++)
        {
            if (!elements[i].IsEnhanced) continue;
            _flipSequences.Add(FlipInstance(i, elements[i]));
        }

        if (_flipSequences.Count == 0) return;
        _flipSoundDelay = PlaySeAfter(_flipDelay + _enhancedSeDelay, SeId.AbilityEnhanced);
    }

    // delay秒後にSEを鳴らす。0以下ならその場で鳴らし、nullを返す
    Tween PlaySeAfter(float delay, SeId id)
    {
        if (delay > 0f) return DOVirtual.DelayedCall(delay, () => _soundPlayer.PlaySe(id), false).SetLink(gameObject);

        _soundPlayer.PlaySe(id);
        return null;
    }

    // index番目のパネルをY軸で90°まで閉じ、変化用パネルに差し替えてから-90°→0°で開く
    Sequence FlipInstance(int index, AbilitySelectElement element)
    {
        var front = _abilityInstances[index];
        // 差し替え先は先に作って隠しておく(後半のTweenの対象をSequence組み立て時に決めるため)
        var back = CreateAbilityChildView(_enhancedAbilityElementPrefab);
        back.Setup(element, true);
        back.RectTransform.localEulerAngles = new Vector3(0f, -90f, 0f);
        back.gameObject.SetActive(false);

        float halfDuration = _flipDuration / 2f;
        var sequence = DOTween.Sequence()
            .AppendInterval(_flipDelay)
            .Append(front.RectTransform.DOLocalRotate(new Vector3(0f, 90f, 0f), halfDuration).SetEase(Ease.InQuad))
            .AppendCallback(() =>
            {
                back.RectTransform.anchoredPosition = front.RectTransform.anchoredPosition;
                back.gameObject.SetActive(true);
                _abilityInstances[index] = back;
                Destroy(front.gameObject);
                UpdateSelection();
                UpdateAbilityDetail();
            })
            .Append(back.RectTransform.DOLocalRotate(Vector3.zero, halfDuration).SetEase(Ease.OutQuad))
            .SetLink(gameObject);
        return sequence;
    }

    // 進行中の裏返しを終わりまで飛ばす(差し替えのコールバックも呼ばれる)
    void CompleteFlips()
    {
        foreach (var sequence in _flipSequences)
        {
            if (sequence.IsActive()) sequence.Complete(true);
        }
        _flipSequences.Clear();
        _flipSoundDelay?.Kill();
        _flipSoundDelay = null;
    }

    // 確認中はパネルを本来位置+_slideOffsetへ、確認を終えたら本来位置へ動かす
    void SlideForInspection(bool isInspecting)
    {
        if (_abilityInstances.Count == 0) return;

        CancelListShownSound();
        if (_showSequence.IsActive()) _showSequence.Complete(true);
        CompleteFlips();

        for (int i = 0; i < _abilityInstances.Count && i < _abilityPositions.Count; i++)
        {
            var rect = _abilityInstances[i].RectTransform;
            var target = isInspecting ? _abilityPositions[i] + _slideOffset : _abilityPositions[i];
            rect.DOKill();
            rect.DOAnchorPos(target, _inspectSlideDuration).SetEase(Ease.OutQuad).SetLink(rect.gameObject);
        }
    }

    void CancelListShownSound()
    {
        _listShownSoundDelay?.Kill();
        _listShownSoundDelay = null;
    }

    void HideAbilityElements()
    {
        CancelListShownSound();

        // 裏返しの途中なら、差し替えを済ませてから退場させる(元のパネルが破棄済み・変化用パネルが未登録のまま残らないように)
        CompleteFlips();

        var instances = new List<AbilitySelect_ChildView>(_abilityInstances);
        _abilityInstances.Clear();

        var confirmedAbility = _viewModel.LastConfirmedAbility;

        // 直前のカーソルリセット(BattleCursorSystemがAbilitySelectElementsのクリアに反応して0へ戻す)により
        // UpdateSelectionが古いインデックスで塗り直されている可能性があるため、選択状態をアビリティの同一性で再度確定させる
        bool hasSelectedInstance = instances.Exists(inst => inst.Ability == confirmedAbility);
        if (hasSelectedInstance) _viewModel.NotifyAbilityMenuHidden(false);

        for (int i = 0; i < instances.Count; i++)
        {
            var instance = instances[i];
            bool isSelected = instance.Ability == confirmedAbility;
            instance.SetSelected(isSelected);
            HideInstance(instance, i, isSelected ? _selectedAbilityHideDelay : 0f, isSelected);
        }

        // 選択されたアビリティのオブジェクトがスライドアウトを開始するタイミング(HideInstanceのisSelected分岐、OnStart)で
        // ターゲットカーソルも非表示にする。選択されたインスタンスが無い場合(通常発生しない想定)は、
        // 待つ対象が無いためここで即座に非表示にする
        if (!hasSelectedInstance) HideEnemyTargetCursor();
    }

    // 対象のインスタンスをdelay秒待ってから本来位置+_slideOffsetへスライドアウトさせ、完了後に破棄する。
    // isSelectedの場合、delay経過後スライドが始まる瞬間(OnStart)でターゲットカーソルを非表示にし、
    // 退場が完了したタイミング(OnComplete)でNotifyAbilityMenuHidden(true)を通知する。
    void HideInstance(AbilitySelect_ChildView instance, int index, float delay, bool isSelected)
    {
        var basePosition = index < _abilityPositions.Count ? _abilityPositions[index] : instance.RectTransform.anchoredPosition;

        var tween = instance.RectTransform.DOAnchorPos(basePosition + _slideOffset, _hideDuration)
            .SetEase(Ease.Linear)
            .SetDelay(delay);

        if (isSelected) tween.OnStart(HideEnemyTargetCursor);

        tween.OnComplete(() =>
        {
            if (instance != null) Destroy(instance.gameObject);
            if (isSelected) _viewModel.NotifyAbilityMenuHidden(true);
        });
    }

    void HideEnemyTargetCursor()
    {
        _isAbilityMenuAnimationFinished = false;
        UpdateEnemyTargetCursor();
        UpdateAbilityDetail();
    }

    // 詳細説明の吹き出しは、IsShowingAbilityDetailがtrueかつスライドイン完了後(スライドアウト中でない)のときだけ表示する。
    // 表示中は選択中のアビリティパネルの位置へ合わせ、文面もそのアビリティのものに差し替える
    void UpdateAbilityDetail()
    {
        int abilityIndex = _viewModel.AbilityCursorIndex.CurrentValue;
        // 説明文が未設定のアビリティでは、空の吹き出しを出さないよう表示しない
        bool canShow = _viewModel.IsShowingAbilityDetail.CurrentValue
            && _isAbilityMenuAnimationFinished
            && abilityIndex >= 0 && abilityIndex < _abilityInstances.Count
            && !string.IsNullOrEmpty(_abilityInstances[abilityIndex].DetailAbility.Description);

        if (!canShow)
        {
            _abilityDetailWindow.gameObject.SetActive(false);
            return;
        }

        var panel = _abilityInstances[abilityIndex];
        _abilityDetailWindow.Setup(panel.DetailAbility);

        // 吹き出しはアビリティパネルと別のCanvasに置いているため、ワールド座標でパネルに重ねてから親基準のオフセットを足す
        _abilityDetailWindow.PointTo(panel.RectTransform.position, _abilityDetailOffset);

        _abilityDetailWindow.gameObject.SetActive(true);
    }

    // アビリティリストのスライドイン完了前・スライドアウト中はターゲットカーソルも非表示にする
    // (IsSelectingAlly=State B中であっても非表示にはしない)。
    // 表示中は、選択中の敵のTransformをFieldCharacter_ParentViewで解決し、その位置へMoveToで合わせ直す。
    void UpdateEnemyTargetCursor()
    {
        if (!_isAbilityMenuAnimationFinished)
        {
            _enemyTargetCursor.gameObject.SetActive(false);
            return;
        }

        _enemyTargetCursor.gameObject.SetActive(true);

        var elements = _viewModel.EnemyTargetSelectElements.CurrentValue;
        int cursorIndex = _viewModel.EnemyTargetCursorIndex.CurrentValue;
        var element = elements.FirstOrDefault(e => e.Index == cursorIndex);
        if (element == null) return;

        if (!_fieldCharacterParentView.TryGetTransform(element.Target, out var transform))
        {
            Debug.LogError($"{nameof(BattleMenu_ParentView)}: {element.Target.Name} に対応するTransformが見つかりません。");
            return;
        }

        _enemyTargetCursor.MoveTo(transform.position + _enemyTargetHeadOffset, _worldCamera, _canvasRectTransform);
    }

    AbilitySelect_ChildView CreateAbilityChildView() => CreateAbilityChildView(_abilityElementPrefab);

    AbilitySelect_ChildView CreateAbilityChildView(GameObject prefab)
    {
        var instance = Instantiate(prefab, _abilityListRoot);

        var childView = instance.GetComponent<AbilitySelect_ChildView>();
        if (childView == null) Debug.LogError($"{prefab.name} にAbilitySelect_ChildViewがアタッチされていません");

        return childView;
    }
}
