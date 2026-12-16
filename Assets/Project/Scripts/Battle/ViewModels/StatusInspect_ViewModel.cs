using System.Collections.Generic;
using System.Linq;
using R3;
using UnityEngine;

// StatusInspectCursorSystemの行一覧を、表示用の値(StatusInspectRowData)へ写してViewへ渡すViewModel。
// 効果のアイコンは頭上の列と同じ見た目にするため、StatusEffectDisplay_ViewModelの写し方(ToIconData)を使う。
public class StatusInspect_ViewModel
{
    // specialParameterManager: 特殊パラメータの行に出す今の値を読む。nullなら初期値を出す
    public StatusInspect_ViewModel(StatusInspectCursorSystem cursorSystem, StatusEffectDisplay_ViewModel statusEffectDisplayViewModel,
        SpecialParameterManager specialParameterManager = null)
    {
        _statusEffectDisplayViewModel = statusEffectDisplayViewModel;
        _specialParameterManager = specialParameterManager;

        Rows = cursorSystem.Rows
            .Select(rows => (IReadOnlyList<StatusInspectRowData>)rows.Select(ToRowData).ToList())
            .ToReadOnlyReactiveProperty(new List<StatusInspectRowData>());
        CursorIndex = cursorSystem.CursorIndex.ToReadOnlyReactiveProperty();
    }

    readonly StatusEffectDisplay_ViewModel _statusEffectDisplayViewModel;
    readonly SpecialParameterManager _specialParameterManager;

    // 表示する行(上から順)。確認中でなければ空
    public ReadOnlyReactiveProperty<IReadOnlyList<StatusInspectRowData>> Rows { get; }
    // Rows上のカーソル位置
    public ReadOnlyReactiveProperty<int> CursorIndex { get; }

    StatusInspectRowData ToRowData(StatusInspectRow row)
    {
        if (row.IsCharacter)
        {
            return StatusInspectRowData.ForCharacter(ResolveCharacterName(row.Character), row.Character.Icon, row.IsExpanded);
        }
        if (row.IsSpecialParameter)
        {
            return ToSpecialParameterRowData(row);
        }
        var effect = row.Effect;
        return StatusInspectRowData.ForEffect(effect.Name, _statusEffectDisplayViewModel.ToIconData(effect), effect.Asset.Description, row.IsExpanded);
    }

    // 特殊パラメータの行は効果の行と同じ見た目で出す。名前の後ろに「今の値/最大値」を付け、アイコンはバフの地の色に名前の1文字目、
    // 右下の数字(効果では残りターン)には今の値を出す
    StatusInspectRowData ToSpecialParameterRowData(StatusInspectRow row)
    {
        var parameter = row.SpecialParameter;
        int value = _specialParameterManager?.GetValue(row.Character.Id, parameter) ?? parameter.InitialValue;
        var icon = new StatusEffectIconData(null, FirstLetter(parameter.Name), true, EffectFrame.None, value, 0);
        return StatusInspectRowData.ForEffect($"{parameter.Name} {value}/{parameter.MaxValue}", icon, parameter.Description, row.IsExpanded);
    }

    static string FirstLetter(string name) =>
        string.IsNullOrEmpty(name) ? string.Empty : System.Globalization.StringInfo.GetNextTextElement(name);

    // 敵は同じ名前の個体を見分けるため、名前の後ろにPartyIndex由来のA/B/Cを付ける(頭上パネルのアルファベットIDと同じ対応)
    static string ResolveCharacterName(CharacterStatus character) =>
        character.Team == CharacterTeam.Enemy ? character.Name + (char)('A' + character.PartyIndex) : character.Name;
}

// 確認画面の行1件ぶんの表示用の値。ViewにModelの型(CharacterStatus・ActiveStatusEffect)を触らせないため写して作る
public class StatusInspectRowData
{
    StatusInspectRowData(bool isCharacter, string name, Sprite icon, StatusEffectIconData effectIcon, string description, bool isExpanded)
    {
        IsCharacter = isCharacter;
        Name = name;
        Icon = icon;
        EffectIcon = effectIcon;
        Description = description;
        IsExpanded = isExpanded;
    }

    public static StatusInspectRowData ForCharacter(string name, Sprite icon, bool isExpanded) =>
        new(true, name, icon, default, string.Empty, isExpanded);

    public static StatusInspectRowData ForEffect(string name, StatusEffectIconData effectIcon, string description, bool isExpanded) =>
        new(false, name, null, effectIcon, description ?? string.Empty, isExpanded);

    public bool IsCharacter { get; } // キャラの行か(falseなら効果の行)
    public string Name { get; } // キャラ名(敵はA/B/C付き)または効果名
    public Sprite Icon { get; } // キャラの行のアイコン画像(キャラアセットのIcon)。効果の行ではnull
    public StatusEffectIconData EffectIcon { get; } // 効果の行のアイコン表示値(頭上の列と同じ)。キャラの行では既定値
    public string Description { get; } // 効果の説明文(アセットに手書きしたもの)。空なら表示側で「説明なし」を出す
    public bool IsExpanded { get; } // キャラ: 効果一覧が開いているか / 効果: 説明文が開いているか
}
