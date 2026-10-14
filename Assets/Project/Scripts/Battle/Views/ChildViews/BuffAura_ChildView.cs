using System;
using System.Collections.Generic;
using UnityEngine;

// 加護をまとっている間、キャラクターの全身にオーラを表示するView。キャラクターのモデルプレハブに付ける。
// 「加護 → オーラのGameObject(このプレハブの子に非表示で置いておく)」の対応表を持ち(D-152)、
// 毎フレーム加護の有無を読んで、変わったオーラだけ表示を切り替える(状態効果の変更通知は使わない。D-151)。
// 表示を切り替えるだけで、オーラの生成・破棄はしない。
public class BuffAura_ChildView : MonoBehaviour
{
    [Serializable]
    public struct AuraEntry
    {
        public BuffDataAsset Buff; // この加護をまとっている間、Auraを表示する
        public GameObject Aura; // 表示を切り替えるオーラ(このプレハブの子)
    }

    [SerializeField] List<AuraEntry> _auras = new(); // 加護とオーラの対応表

    ICharacterBuffState _buffState;
    bool[] _isShown;

    // FieldCharacter_ParentViewがモデル生成時に呼ぶ。buffStateは状態のコピーではなく中身をそのまま見ているので、以降の変化も読める
    public void Bind(ICharacterBuffState buffState)
    {
        _buffState = buffState;
        _isShown = new bool[_auras.Count];

        // 前回の表示状態を「非表示」として揃え、最初のUpdateで今の状態に合わせる
        for (int i = 0; i < _auras.Count; i++)
        {
            if (_auras[i].Aura != null) _auras[i].Aura.SetActive(false);
        }
    }

    void Update()
    {
        if (_buffState == null) return;

        for (int i = 0; i < _auras.Count; i++)
        {
            var entry = _auras[i];
            if (entry.Buff == null || entry.Aura == null) continue;

            var hasBuff = _buffState.HasBuff(entry.Buff.Id);
            if (hasBuff == _isShown[i]) continue;

            _isShown[i] = hasBuff;
            entry.Aura.SetActive(hasBuff);
        }
    }
}
