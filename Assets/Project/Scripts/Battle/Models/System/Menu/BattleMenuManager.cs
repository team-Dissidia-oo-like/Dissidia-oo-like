using System.Collections.Generic;
using System.Linq;
using R3;

// 手番キャラのアビリティ選択・対象選択の状態を管理する。
//
// 「単体の敵ターゲット」はアビリティの種類によらず常に必要(将来の「敵を吹き飛ばす」等の追加効果向け)なため、
// アビリティ選択と敵ターゲット選択は同一画面上の2つのカーソル(BattleCursorSystem)で同時に行う(State A)。
// ただしSingleAllyだけは「どの味方を対象にするか」の選択が別途必要なため、
// State AでFire(確定)した後、SingleAllyの場合のみ味方選択(State B)に遷移する1段階だけの画面遷移を持つ。
public class BattleMenuManager
{
    CharacterStatus _actor;
    IReadOnlyList<CharacterStatus> _characters;

    AbilityDataAsset _pendingAbility;
    CharacterStatus _pendingEnemyTarget;

    readonly ReactiveProperty<List<AbilitySelectElement>> _abilitySelectElements = new(new List<AbilitySelectElement>());
    public ReadOnlyReactiveProperty<List<AbilitySelectElement>> AbilitySelectElements => _abilitySelectElements;

    readonly ReactiveProperty<List<TargetSelectElement>> _enemyTargetSelectElements = new(new List<TargetSelectElement>());
    public ReadOnlyReactiveProperty<List<TargetSelectElement>> EnemyTargetSelectElements => _enemyTargetSelectElements;

    readonly ReactiveProperty<List<TargetSelectElement>> _allyTargetSelectElements = new(new List<TargetSelectElement>());
    public ReadOnlyReactiveProperty<List<TargetSelectElement>> AllyTargetSelectElements => _allyTargetSelectElements;

    // true = State B(味方選択中)。falseの間はState A(アビリティ+敵ターゲット選択中)
    readonly ReactiveProperty<bool> _isSelectingAlly = new(false);
    public ReadOnlyReactiveProperty<bool> IsSelectingAlly => _isSelectingAlly;

    readonly Subject<BattleAbilitySelection> _onSelectionConfirmed = new();
    public Observable<BattleAbilitySelection> OnSelectionConfirmed => _onSelectionConfirmed;

    // 確定が受け付けられたとき流す(味方選択への遷移を含む)
    readonly Subject<Unit> _onConfirmed = new();
    public Observable<Unit> OnConfirmed => _onConfirmed;

    // 味方選択をやめたとき流す
    readonly Subject<Unit> _onCanceled = new();
    public Observable<Unit> OnCanceled => _onCanceled;

    // アビリティ一覧の非表示演出(選択されたアビリティの退場演出)が完了しているかどうか。
    // Viewが演出の開始/終了に合わせてNotifyAbilityMenuHiddenを呼び、BattleLoopはこれがtrueになるまで
    // EndTurn(ターンノードの消化)を待機する。
    readonly ReactiveProperty<bool> _isAbilityMenuHidden = new(true);
    public ReadOnlyReactiveProperty<bool> IsAbilityMenuHidden => _isAbilityMenuHidden;

    public void NotifyAbilityMenuHidden(bool isHidden)
    {
        _isAbilityMenuHidden.Value = isHidden;
    }

    // 直近に確定したアビリティ。Viewが非表示演出で「選択されたアビリティ」を判定するために使う。
    // AbilitySelectElementsをクリアする直前に必ず更新される単純なフィールドのため、
    // (OnSelectionConfirmedのようなイベント経由とは違い)購読タイミングに依存せず参照時点で必ず最新の値になる。
    public AbilityDataAsset LastConfirmedAbility { get; private set; }

    // 手番キャラのアビリティ選択を開始する(プレイヤー手番開始時に呼ばれる想定)。
    // 各アビリティの使用可否・変化後の表示名・すり替わり先はこの時点のcontextで1回だけ判定する(選択中にバフ状態が変わる経路は無い)。
    // contextを渡さない場合はすべて使える・変化なし・すり替わりなし扱い(使用条件を必要としない呼び出し元・テスト向け。本番のBattleLoopは必ず渡す)
    public void StartSelection(CharacterStatus actor, IReadOnlyList<CharacterStatus> characters, IAbilityContext context = null)
    {
        _actor = actor;
        _characters = characters;
        _isSelectingAlly.Value = false;

        _abilitySelectElements.Value = actor.Abilities
            .Select(CreateAbilityElement(context))
            .ToList();

        _enemyTargetSelectElements.Value = _characters
            .Where(c => c.Team != _actor.Team && c.IsAlive)
            .Select((target, index) => new TargetSelectElement(target, index))
            .ToList();
    }

    // 残り回数は実際に使うアビリティ(すり替わり先)の分を、使用可否などと同じくこの時点で1回だけ引く。
    // チャージは一覧に並ぶアビリティ(すり替わる前)の分を引く(D-263)
    static System.Func<AbilityDataAsset, int, AbilitySelectElement> CreateAbilityElement(IAbilityContext context) => (ability, index) =>
    {
        var resolved = context == null ? ability : ability.ResolveVariant(context);
        int? charge = context == null || ability.ChargeRequired <= 0 ? null : context.GetSelfCharge(ability);
        int? remainingUses = context == null || resolved.MaxUses <= 0 ? null : context.GetSelfRemainingUses(resolved);
        return new AbilitySelectElement(
            ability,
            index,
            context == null || ability.IsUsable(context),
            context == null ? null : ability.ResolveEnhancedName(context),
            resolved,
            remainingUses,
            charge.HasValue ? (float?)charge.Value / ability.ChargeRequired : null,
            remainingUses.HasValue && context.WillSelfSkipUseCost());
    };

    // State AでFire時、その瞬間の両カーソル位置を渡して確定を試みる。
    // SingleAllyならState B(味方選択)へ遷移し、それ以外は候補が揃っていればその場で選択を確定する。
    public void Confirm(int abilityIndex, int enemyTargetIndex)
    {
        if (_isSelectingAlly.Value) return;

        var abilityElement = _abilitySelectElements.CurrentValue.FirstOrDefault(e => e.Index == abilityIndex);
        // 使えない選択肢はグレーで一覧に残しカーソルも止まれるが、確定はさせない(D-146)
        if (abilityElement == null || !abilityElement.IsUsable) return;
        var ability = abilityElement.Ability;

        var enemyTarget = _enemyTargetSelectElements.CurrentValue.FirstOrDefault(e => e.Index == enemyTargetIndex)?.Target;
        if (enemyTarget == null) return;

        if (ability.Target == AbilityTarget.SingleAlly)
        {
            _pendingAbility = ability;
            _pendingEnemyTarget = enemyTarget;
            _allyTargetSelectElements.Value = _characters
                .Where(c => c.Team == _actor.Team && c.IsAlive)
                .Select((target, index) => new TargetSelectElement(target, index))
                .ToList();
            _isSelectingAlly.Value = true;
            _onConfirmed.OnNext(Unit.Default);
            return;
        }

        // OnSelectionConfirmedはBattleLoop側の継続処理(EndTurn等)の引き金になるため、
        // View側の状態更新(LastConfirmedAbilityの確定→一覧クリアによる非表示演出の開始)を必ず先に完了させる
        LastConfirmedAbility = ability;
        _abilitySelectElements.Value = new List<AbilitySelectElement>();
        _onConfirmed.OnNext(Unit.Default);
        _onSelectionConfirmed.OnNext(new BattleAbilitySelection(ability, enemyTarget, null));
    }

    // State BでFire時、味方ターゲットカーソル位置を渡して選択を確定する
    public void ConfirmAlly(int allyTargetIndex)
    {
        if (!_isSelectingAlly.Value) return;

        var allyTarget = _allyTargetSelectElements.CurrentValue.FirstOrDefault(e => e.Index == allyTargetIndex)?.Target;
        if (allyTarget == null) return;

        // OnSelectionConfirmedはBattleLoop側の継続処理(EndTurn等)の引き金になるため、
        // View側の状態更新(LastConfirmedAbilityの確定→一覧クリアによる非表示演出の開始)を必ず先に完了させる
        LastConfirmedAbility = _pendingAbility;
        _abilitySelectElements.Value = new List<AbilitySelectElement>();
        _onConfirmed.OnNext(Unit.Default);
        _onSelectionConfirmed.OnNext(new BattleAbilitySelection(_pendingAbility, _pendingEnemyTarget, allyTarget));
        _isSelectingAlly.Value = false;
    }

    // State BでCancel時、味方選択をやめてState Aに戻る
    public void CancelAllySelect()
    {
        if (!_isSelectingAlly.Value) return;
        _isSelectingAlly.Value = false;
        _onCanceled.OnNext(Unit.Default);
    }
}

public readonly struct BattleAbilitySelection
{
    public BattleAbilitySelection(AbilityDataAsset ability, CharacterStatus enemyTarget, CharacterStatus allyTarget)
    {
        Ability = ability;
        EnemyTarget = enemyTarget;
        AllyTarget = allyTarget;
    }

    public AbilityDataAsset Ability { get; }
    public CharacterStatus EnemyTarget { get; }
    public CharacterStatus AllyTarget { get; } // SingleAlly以外はnull
}
