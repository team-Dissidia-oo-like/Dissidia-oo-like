using System;
using System.Collections.Generic;
using System.Linq;
using R3;

// バフ・デバフ確認画面(Dキー押下中)の行・カーソル・展開状態を持つ。
// 確認画面を出すかどうかはBattleCursorSystem.IsInspectingStatusが決め(D-183)、ここはその値に合わせて開閉し、
// 確認中だけW/S(カーソル移動)・Enter(開閉)を受ける。
// 開けるのはキャラ・効果ともに同時に1つだけ(D-185)。キャラの行は確認モードに入った瞬間、効果の行はキャラを開いた瞬間の写しで、
// 表示中は効果の変化を購読しない(アビリティ選択中は誰も行動せず変わらないため。D-184)。
public class StatusInspectCursorSystem
{
    public StatusInspectCursorSystem(BattleInput battleInput, BattleCursorSystem battleCursorSystem,
        BattleMemberManager battleMemberManager, StatusEffectManager statusEffectManager)
    {
        _battleMemberManager = battleMemberManager;
        _statusEffectManager = statusEffectManager;

        battleCursorSystem.IsInspectingStatus.Subscribe(isInspecting =>
        {
            _isInspecting = isInspecting;
            if (isInspecting) Open();
            else Close();
        });
        battleInput.MoveValue.Subscribe(OnMove);
        battleInput.OnFireEvent.Subscribe(_ => OnFire());
    }

    readonly BattleMemberManager _battleMemberManager;
    readonly StatusEffectManager _statusEffectManager;

    // カーソルが止まる行の一覧(上から表示順)。確認中でなければ空
    readonly ReactiveProperty<IReadOnlyList<StatusInspectRow>> _rows = new(Array.Empty<StatusInspectRow>());
    public ReadOnlyReactiveProperty<IReadOnlyList<StatusInspectRow>> Rows => _rows;

    // Rows上のカーソル位置。確認に入るたび0に戻す
    readonly ReactiveProperty<int> _cursorIndex = new(0);
    public ReadOnlyReactiveProperty<int> CursorIndex => _cursorIndex;

    // 入力でカーソル位置が実際に変わったときだけ流す。画面遷移や一覧の更新での位置のリセットでは流さない
    readonly Subject<Unit> _onCursorMoved = new();
    public Observable<Unit> OnCursorMoved => _onCursorMoved;

    // 行を開閉したとき流す
    readonly Subject<Unit> _onConfirmed = new();
    public Observable<Unit> OnConfirmed => _onConfirmed;

    bool _isInspecting;

    // 確認モードに入った瞬間の生存キャラ(味方→敵、それぞれPartyIndex順)
    readonly List<CharacterStatus> _characters = new();

    // 開いているキャラ(null=どれも開いていない)と、開いた瞬間に写したそのキャラの効果(付与順)
    CharacterStatus _expandedCharacter;
    readonly List<ActiveStatusEffect> _expandedEffects = new();

    // 説明文を開いている効果(null=どれも開いていない)
    ActiveStatusEffect _expandedEffect;

    // 説明文を開いている特殊パラメータ(null=どれも開いていない)。効果と同じく、開けるのは説明文1つだけ
    SpecialParameterDataAsset _expandedSpecialParameter;

    // 前回のMove入力での上下方向(-1=上, 1=下, 0=なし)。上下が新たに押されたときだけカーソルを動かすために使う。
    // 確認中でなくても更新し続け、Sを押したままDを押した瞬間にカーソルが動かないようにする
    int _previousVertical;

    void Open()
    {
        _characters.Clear();
        _characters.AddRange(_battleMemberManager.Characters
            .Where(c => c.IsAlive)
            .OrderBy(c => c.Team == CharacterTeam.Player ? 0 : 1)
            .ThenBy(c => c.PartyIndex));
        ResetExpansion();
        _cursorIndex.Value = 0;
        PublishRows();
    }

    void Close()
    {
        _characters.Clear();
        ResetExpansion();
        _cursorIndex.Value = 0;
        PublishRows();
    }

    void ResetExpansion()
    {
        _expandedCharacter = null;
        _expandedEffects.Clear();
        _expandedEffect = null;
        _expandedSpecialParameter = null;
    }

    void OnMove(Dictionary<Vector, bool> moveVector)
    {
        int vertical = 0;
        if (moveVector[Vector.Up]) vertical = -1;
        else if (moveVector[Vector.Down]) vertical = 1;

        // 左右の押下・解放でも通知が来るため、上下方向が前回から変化したときだけ移動量として扱う(BattleCursorSystemと同じ)
        int delta = vertical != _previousVertical ? vertical : 0;
        _previousVertical = vertical;

        if (!_isInspecting || delta == 0) return;

        int maxIndex = _rows.Value.Count - 1;
        if (maxIndex < 0) return;
        int next = Math.Clamp(_cursorIndex.Value + delta, 0, maxIndex);
        if (next == _cursorIndex.Value) return;
        _cursorIndex.Value = next;
        _onCursorMoved.OnNext(Unit.Default);
    }

    void OnFire()
    {
        if (!_isInspecting) return;

        var rows = _rows.Value;
        int index = _cursorIndex.Value;
        if (index < 0 || index >= rows.Count) return;

        var row = rows[index];
        if (row.IsCharacter)
        {
            ToggleCharacter(row.Character);
        }
        else if (row.IsSpecialParameter)
        {
            // 説明文は行にならないので、開閉しても行の並びは変わらずカーソルもそのまま
            bool isOpening = _expandedSpecialParameter != row.SpecialParameter;
            _expandedEffect = null;
            _expandedSpecialParameter = isOpening ? row.SpecialParameter : null;
            PublishRows();
        }
        else
        {
            bool isOpening = _expandedEffect != row.Effect;
            _expandedSpecialParameter = null;
            _expandedEffect = isOpening ? row.Effect : null;
            PublishRows();
        }
        _onConfirmed.OnNext(Unit.Default);
    }

    // 開いていれば閉じ、閉じていれば(他のキャラを閉じてから)開く。開閉後もカーソルは押したキャラの行に残す
    void ToggleCharacter(CharacterStatus character)
    {
        bool isOpening = _expandedCharacter != character;
        ResetExpansion();
        if (isOpening)
        {
            _expandedCharacter = character;
            _expandedEffects.AddRange(_statusEffectManager.GetActiveEffects(character.Id).OrderBy(e => e.AppliedOrder));
        }

        // 上のキャラが閉じると行がずれるため、押したキャラの行を探し直してカーソルを合わせる
        _cursorIndex.Value = _characters.IndexOf(character) + RowCountBefore(character);
        PublishRows();
    }

    // characterより上に並ぶ特殊パラメータ・効果の行の数(開いているキャラがcharacterより上にあるときだけその数)
    int RowCountBefore(CharacterStatus character)
    {
        if (_expandedCharacter == null) return 0;
        return _characters.IndexOf(_expandedCharacter) < _characters.IndexOf(character)
            ? _expandedCharacter.SpecialParameters.Count + _expandedEffects.Count
            : 0;
    }

    void PublishRows()
    {
        var rows = new List<StatusInspectRow>();
        foreach (var character in _characters)
        {
            bool isExpanded = character == _expandedCharacter;
            rows.Add(new StatusInspectRow(character, null, isExpanded));
            if (!isExpanded) continue;
            // 特殊パラメータ(ボルテージ)は効果より上に並べる。値は行に持たせず、表示側が開いた時点の値を読む
            foreach (var parameter in character.SpecialParameters)
            {
                rows.Add(StatusInspectRow.ForSpecialParameter(character, parameter, parameter == _expandedSpecialParameter));
            }
            foreach (var effect in _expandedEffects)
            {
                rows.Add(new StatusInspectRow(character, effect, effect == _expandedEffect));
            }
        }
        _rows.Value = rows;
    }
}
