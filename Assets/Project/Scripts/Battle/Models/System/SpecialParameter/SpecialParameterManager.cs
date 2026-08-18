using System.Collections.Generic;
using System.Linq;

// 特殊パラメータ(例: ボルテージ)は持続ターンで消えるバフ・デバフと異なり、
// 戦闘不能になる等の明示的なリセット以外では消えない永続カウンタとして扱う。
public class SpecialParameterManager
{
    public SpecialParameterManager(TurnManager turnManager)
    {
        turnManager.TurnEnded += HandleTurnEnded;
    }

    readonly Dictionary<string, List<ActiveSpecialParameter>> _parametersByCharacterId = new();

    // そのキャラクターがこの特殊パラメータを持つことを登録する(戦闘開始時などに呼ぶ想定)。
    // 既に登録済みなら何もしない。
    public void Register(string characterId, SpecialParameterDataAsset parameter)
    {
        var list = GetOrCreateList(characterId);
        if (list.Any(p => p.Asset == parameter))
        {
            return;
        }
        list.Add(new ActiveSpecialParameter(parameter));
    }

    public int GetValue(string characterId, SpecialParameterDataAsset parameter)
    {
        var entry = GetOrCreateList(characterId).FirstOrDefault(p => p.Asset == parameter);
        return entry?.Value ?? parameter.InitialValue;
    }

    // 戦闘不能になった際に、そのキャラクターが持つ全ての特殊パラメータを初期値へ戻す(呼び出し元は未実装)。
    public void ResetAll(string characterId)
    {
        foreach (var entry in GetOrCreateList(characterId))
        {
            entry.Value = entry.Asset.InitialValue;
        }
    }

    void HandleTurnEnded(CharacterStatus actor)
    {
        if (!_parametersByCharacterId.TryGetValue(actor.Id, out var list))
        {
            return;
        }

        foreach (var entry in list)
        {
            entry.Value = System.Math.Min(entry.Value + 1, entry.Asset.MaxValue);
        }
    }

    List<ActiveSpecialParameter> GetOrCreateList(string characterId)
    {
        if (!_parametersByCharacterId.TryGetValue(characterId, out var list))
        {
            list = new List<ActiveSpecialParameter>();
            _parametersByCharacterId[characterId] = list;
        }
        return list;
    }
}
