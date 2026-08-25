using UnityEngine;
using UnityEngine.UI;

// ターン順ストリップの1ノード。アイコン表示と、Turn_ParentViewから操作される拡大縮小/フェード用の参照を公開する。
// アイコンはCharacterStatus.Iconではなく、陣営(Team)とパーティ内の並び順(PartyIndex)に応じてここで用意した6種のSpriteから出し分ける。
public class TurnNode_ChildView : MonoBehaviour
{
    [SerializeField] Image _iconImage;

    [SerializeField] Sprite _player1Icon;
    [SerializeField] Sprite _player2Icon;
    [SerializeField] Sprite _player3Icon;
    [SerializeField] Sprite _enemy1Icon;
    [SerializeField] Sprite _enemy2Icon;
    [SerializeField] Sprite _enemy3Icon;

    // プレイヤーの場合のみ、そのキャラクターのDataAsset.Iconを表示する(敵の場合は非表示)
    [SerializeField] Image _playerIconImage;

    public RectTransform RectTransform => (RectTransform)transform;
    public Image Icon => _iconImage;

    public void Setup(TurnNode node)
    {
        _iconImage.sprite = ResolveIcon(node.Actor);

        bool isPlayer = node.Actor.Team == CharacterTeam.Player;
        _playerIconImage.gameObject.SetActive(isPlayer);
        if (isPlayer) _playerIconImage.sprite = node.Actor.Icon;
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
            0 => _enemy1Icon,
            1 => _enemy2Icon,
            _ => _enemy3Icon,
        };
    }
}
