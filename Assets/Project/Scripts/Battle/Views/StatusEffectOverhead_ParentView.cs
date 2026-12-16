using System.Collections.Generic;
using System.Linq;
using R3;
using UnityEngine;
using VContainer;

// 味方・敵の全キャラクターぶん、状態効果アイコン列(StatusEffectOverhead_ChildView)を初期化時に1回だけ生成し、
// それぞれの3Dモデルの頭上に追従させる。3Dモデルは戦闘開始演出(FieldCharacter_ParentView)の中で出そろうため、
// 追従先の設定と表示は演出完了(IsIntroFinished)後に行う。
public class StatusEffectOverhead_ParentView : MonoBehaviour
{
    [SerializeField] RectTransform _nodeRoot; // 生成した要素の親。座標変換の基準にもするので、Canvas全面に広げたRectTransformを割り当てる
    [SerializeField] StatusEffectOverhead_ChildView _nodePrefab; // 1キャラぶんのアイコン列のプレハブ
    [SerializeField] CanvasGroup _canvasGroup; // 戦闘開始演出が完了するまで非表示にしておくためのCanvasGroup(初期値はalpha:0)
    [SerializeField] float _allyHeadMargin = 0.15f; // 味方の3Dモデルの見た目の上端(Rendererのbounds)から、さらに上へ浮かせる高さ(ワールド単位)
    [SerializeField] Vector2 _allyCanvasOffset = new(0, 12f); // 味方のアイコン列をCanvas上で上へずらす量(列の中心が頭上に来るため、列の下半分がモデルにかからないようにする)
    [SerializeField] Vector3 _allyFallbackWorldOffset = new(0, 1.8f, 0); // 味方の3DモデルにRendererが見つからないときに使う頭上オフセット
    [SerializeField] Vector3 _enemyWorldOffset = new(0, 1.5f, 0); // 敵の頭上オフセット(EnemyStatus_ParentViewの_headOffsetと揃え、敵パネルと同じ高さを基準にする)
    [SerializeField] Vector2 _enemyCanvasOffset = new(0, 45f); // 敵だけ、頭上の敵パネルと重ならないようCanvas上で上へずらす量

    readonly List<(CharacterStatus character, StatusEffectOverhead_ChildView view)> _nodes = new();
    FieldCharacter_ParentView _fieldCharacterParentView;

    [Inject]
    public void Construct(AllyStatus_ViewModel allyStatusViewModel, EnemyStatus_ViewModel enemyStatusViewModel, StatusEffectDisplay_ViewModel statusEffectDisplayViewModel, BattleIntro_ViewModel battleIntroViewModel, FieldCharacter_ParentView fieldCharacterParentView,
        SpecialParameterDisplay_ViewModel specialParameterDisplayViewModel)
    {
        _fieldCharacterParentView = fieldCharacterParentView;

        foreach (var character in allyStatusViewModel.Allies.Concat(enemyStatusViewModel.Enemies))
        {
            var view = Instantiate(_nodePrefab, _nodeRoot);
            view.Bind(statusEffectDisplayViewModel.ObserveEffects(character.Id));
            // 特殊パラメータ(ボルテージ)を持つキャラは、アイコン列の横に値を出す
            view.BindSpecialParameter(specialParameterDisplayViewModel.ObserveText(character));
            _nodes.Add((character, view));
        }

        battleIntroViewModel.IsIntroFinished.Subscribe(OnIntroFinished).AddTo(this);
    }

    // 戦闘開始演出の完了通知を受けて、各キャラクターの3Dモデルを追従先に設定してから表示する
    void OnIntroFinished(bool isFinished)
    {
        if (!isFinished) return;

        foreach (var (character, view) in _nodes)
        {
            if (view == null) continue;
            if (!_fieldCharacterParentView.TryGetTransform(character, out var target))
            {
                Debug.LogError($"{nameof(StatusEffectOverhead_ParentView)}: {character.Name} の3Dモデルが見つかりません。");
                continue;
            }

            if (character.Team == CharacterTeam.Enemy)
            {
                view.SetTrackingTarget(target, _nodeRoot, Camera.main, _enemyWorldOffset, _enemyCanvasOffset);
            }
            else
            {
                view.SetTrackingTarget(target, _nodeRoot, Camera.main, ResolveAllyWorldOffset(target), _allyCanvasOffset);
            }
        }

        _canvasGroup.alpha = 1f;
    }

    // 味方は画面上でアイコン列が3Dモデルに重ならないよう、モデルの見た目の上端(この時点の姿勢でのRendererのbounds)より上に置く。
    // 体格はキャラごとに違うため固定値では決めない。パーティクル(加護のオーラ等)は範囲が広く上端を押し上げてしまうので対象外にする
    Vector3 ResolveAllyWorldOffset(Transform target)
    {
        var hasBounds = false;
        var top = float.MinValue;
        foreach (var renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (renderer is ParticleSystemRenderer) continue;
            top = Mathf.Max(top, renderer.bounds.max.y);
            hasBounds = true;
        }

        if (!hasBounds) return _allyFallbackWorldOffset;
        return new Vector3(0f, top - target.position.y + _allyHeadMargin, 0f);
    }
}
