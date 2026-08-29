using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// ターン順ストリップの1ノード。アイコン表示と、Turn_ParentViewから操作される拡大縮小/フェード用の参照を公開する。
// アイコンはCharacterStatus.Iconではなく、陣営(Team)とパーティ内の並び順(PartyIndex)に応じてここで用意した6種のSpriteから出し分ける。
// 敵側はEnemyStatus_ChildViewで定義するアルファベットID(A/B/C)の画像(Enemy_A/B/C.png)と同じ素材を参照する。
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

    // このオブジェクト自体に付いているImage(背景枠など)。フェードアウト時のみ触るためInspectorには出さない
    Image _rootImage;

    public RectTransform RectTransform => (RectTransform)transform;

    void Awake()
    {
        _rootImage = GetComponent<Image>();
    }

    public void Setup(TurnNode node)
    {
        _iconImage.sprite = ResolveIcon(node.Actor);

        bool isPlayer = node.Actor.Team == CharacterTeam.Player;
        _playerIconImage.gameObject.SetActive(isPlayer);
        if (isPlayer) _playerIconImage.sprite = node.Actor.Icon;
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
