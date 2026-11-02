using System;
using DG.Tweening;
using R3;
using UnityEngine;
using UnityEngine.UI;

// ターン順ストリップの1ノード。アイコン表示と、Turn_ParentViewから操作される拡大縮小/フェード用の参照を公開する。
// アイコンはCharacterStatus.Iconではなく、陣営(Team)とパーティ内の並び順(PartyIndex)に応じてここで用意した6種のSpriteから出し分ける。
// 敵側はEnemyStatus_ChildViewで定義するアルファベットID(A/B/C)の画像(Enemy_A/B/C.png)と同じ素材を参照する。
//
// 担当キャラ(Actor)のCurrentHpを直接購読し、0になった瞬間にActorDiedを発火する(#106)。
// このイベントはUpcomingTurns自体の更新(EndTurn時にのみ発生する、キューの詰め直し)とは独立しており、
// Turn_ParentViewが「ターン消化時と同じ拡大+フェードアウト」を即座に再生するために使う。
// 実際のノード除去・詰め直しは従来通り次のEndTurnでTurn_ParentViewが処理する。
public class TurnNode_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage;

    [SerializeField] Sprite _player1Icon;
    [SerializeField] Sprite _player2Icon;
    [SerializeField] Sprite _player3Icon;
    [SerializeField] Sprite _enemyAIcon;
    [SerializeField] Sprite _enemyBIcon;
    [SerializeField] Sprite _enemyCIcon;

    // プレイヤーの場合のみ、そのキャラクターのDataAsset.Iconを表示する(敵の場合は非表示)
    [SerializeField] Image _playerIconImage;

    // このノードが追加ターン中であることを示す印(D-223)。追加ターン以外は非表示。未設定(null)なら何も出さない
    [SerializeField] GameObject _extraTurnMark;

    // このオブジェクト自体に付いているImage(背景枠など)。フェードアウト時のみ触るためInspectorには出さない
    Image _rootImage;

    // Setupのたびに購読し直す、担当キャラのCurrentHp購読(使い回されるインスタンスが別キャラを担当するため)
    IDisposable _currentHpSubscription;

    // 担当キャラのCurrentHpが0になった瞬間に発火する。Turn_ParentViewがCreateNode時に1回だけ購読し、
    // 実際にどのアニメーションを再生するか(ターン消化時と同じ拡大+フェードアウト)を決定する
    public event Action ActorDied;

    public RectTransform RectTransform => (RectTransform)transform;

    // 表示の基準になるスケール(プレハブに設定した大きさ)。使い回し時はこの大きさへ戻し、退場の拡大もこれを基準にする
    public Vector3 BaseScale { get; private set; } = Vector3.one;

    // 今このノードが表しているキャラ(Setupで更新する)。行動順の並び替えで、同じキャラのノードを対応づけるのに使う
    public CharacterStatus Actor { get; private set; }

    // 追加ターンの印を出し入れする。Turn_ParentViewがTurnManager.ExtraTurnActorに合わせて、先頭ノードに対して呼ぶ
    public void SetExtraTurnMark(bool isVisible)
    {
        if (_extraTurnMark != null) _extraTurnMark.SetActive(isVisible);
    }

    void Awake()
    {
        _rootImage = GetComponent<Image>();
        BaseScale = RectTransform.localScale;
    }

    public void Setup(TurnNode node)
    {
        _currentHpSubscription?.Dispose();

        Actor = node.Actor;
        _iconImage.sprite = ResolveIcon(node.Actor);
        ResetVisualState();

        bool isPlayer = node.Actor.Team == CharacterTeam.Player;
        _playerIconImage.gameObject.SetActive(isPlayer);
        if (isPlayer) _playerIconImage.sprite = node.Actor.Icon;

        _currentHpSubscription = node.Actor.CurrentHp.Subscribe(hp =>
        {
            if (hp <= 0) ActorDied?.Invoke();
        });
    }

    void OnDestroy()
    {
        _currentHpSubscription?.Dispose();
    }

    // このインスタンスは詰め直しのたびに別キャラ担当として使い回されるため、
    // 前の担当キャラの退場アニメーション(拡大+フェードアウト)が残っていた場合に備えて
    // スケール・不透明度を初期状態へ戻す
    void ResetVisualState()
    {
        RectTransform.localScale = BaseScale;
        SetAlpha(_iconImage, 1f);
        SetAlpha(_rootImage, 1f);
        SetAlpha(_playerIconImage, 1f);
    }

    static void SetAlpha(Image image, float alpha)
    {
        var color = image.color;
        color.a = alpha;
        image.color = color;
    }

    // 表示中の全Image(自身のImage、プレイヤーの場合は_playerIconImageも含む)のフェードアウトをsequenceに合流させる
    public void JoinFadeOut(Sequence sequence, float duration)
    {
        sequence.Join(_iconImage.DOFade(0f, duration));
        sequence.Join(_rootImage.DOFade(0f, duration));
        if (_playerIconImage.gameObject.activeSelf)
        {
            sequence.Join(_playerIconImage.DOFade(0f, duration));
        }
    }

    Sprite ResolveIcon(CharacterStatus actor)
    {
        if (actor.Team == CharacterTeam.Player)
        {
            return actor.PartyIndex switch
            {
                0 => _player1Icon,
                1 => _player2Icon,
                _ => _player3Icon,
            };
        }

        return actor.PartyIndex switch
        {
            0 => _enemyAIcon,
            1 => _enemyBIcon,
            _ => _enemyCIcon,
        };
    }
}
