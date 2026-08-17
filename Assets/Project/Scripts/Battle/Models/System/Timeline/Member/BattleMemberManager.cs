using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using VContainer;

public class BattleMemberManager
{
    public BattleMemberManager(BattleSetupData battleSetupData)
    {
        _battleSetupData = battleSetupData;
    }
    readonly BattleSetupData _battleSetupData;
}
