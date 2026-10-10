using System;
using R3;

// 特殊パラメータの書き込み側(登録・行動終了時の増加・戦闘不能時のリセット)を受け持つ。
// SpecialParameterManager自身はトリガーを持たない方針のため、いつ書き込むかはこのクラスに集約する。
// 他クラスから依存注入されないので、BattleLifetimeScopeでRegisterBuildCallbackにより構築を強制している。
public class SpecialParameterTriggerSystem : IDisposable
{
    public SpecialParameterTriggerSystem(
        TurnManager turnManager,
        BattleMemberManager battleMemberManager,
        SpecialParameterManager specialParameterManager)
    {
        _turnManager = turnManager;
        _specialParameterManager = specialParameterManager;

        foreach (var character in battleMemberManager.Characters)
        {
            // 戦闘開始時点で、キャラクターデータに設定された特殊パラメータを全て登録する
            foreach (var parameter in character.SpecialParameters)
            {
                _specialParameterManager.Register(character.Id, parameter);
            }

            // HPが0になった(戦闘不能になった)時点で、そのキャラの特殊パラメータを全て初期値へ戻す
            character.CurrentHp
                .Subscribe(hp =>
                {
                    if (hp <= 0) _specialParameterManager.ResetAll(character.Id);
                })
                .AddTo(_disposables);
        }

        _turnManager.TurnEnded += HandleTurnEnded;
    }

    readonly TurnManager _turnManager;
    readonly SpecialParameterManager _specialParameterManager;
    readonly CompositeDisposable _disposables = new();

    // 行動したキャラが持つ各特殊パラメータを、パラメータごとの行動終了時の増加量だけ増やす。
    // 自分の行動中に戦闘不能になった場合は、HP購読側のリセットがTurnEndedより先に起きているため、
    // ここで増やすと初期値+1になってしまう。生きていない場合は増やさない
    void HandleTurnEnded(CharacterStatus actor)
    {
        if (!actor.IsAlive) return;

        foreach (var parameter in actor.SpecialParameters)
        {
            if (parameter.IncrementOnOwnTurnEnd == 0) continue;
            _specialParameterManager.Increment(actor.Id, parameter, parameter.IncrementOnOwnTurnEnd);
        }
    }

    public void Dispose()
    {
        _turnManager.TurnEnded -= HandleTurnEnded;
        _disposables.Dispose();
    }
}
