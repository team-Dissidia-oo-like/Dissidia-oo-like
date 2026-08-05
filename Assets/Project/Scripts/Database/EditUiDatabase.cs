using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using VContainer.Unity;

public class EditUiDatabase : IAsyncStartable, IDisposable
{
    readonly ReactiveProperty<bool> _isLoadedEditUis = new(false);
    public ReadOnlyReactiveProperty<bool> IsLoadedEditUis => _isLoadedEditUis;
    public Dictionary<EditMenuElementType, GameObject> EditUiObjects {get; private set;}
    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var missionObj = Addressables.LoadAssetAsync<GameObject>("MissionObject").Task.AsUniTask().AttachExternalCancellation(cancellation);

        var difficultyObj = Addressables.LoadAssetAsync<GameObject>("DifficultyObject").Task.AsUniTask().AttachExternalCancellation(cancellation);

        var characterFrameObj = Addressables.LoadAssetAsync<GameObject>("CharacterFrameObject").Task.AsUniTask().AttachExternalCancellation(cancellation);
        var enemyFrameObj = Addressables.LoadAssetAsync<GameObject>("EnemyFrameObject").Task.AsUniTask().AttachExternalCancellation(cancellation);
        var submitObj = Addressables.LoadAssetAsync<GameObject>("SubmitMenuObject").Task.AsUniTask().AttachExternalCancellation(cancellation);

        var characterObj = Addressables.LoadAssetAsync<GameObject>("CharacterObject").Task.AsUniTask().AttachExternalCancellation(cancellation);

        var enemyInformationObj = Addressables.LoadAssetAsync<GameObject>("EnemyInformationObject").Task.AsUniTask().AttachExternalCancellation(cancellation);

        var backObj = Addressables.LoadAssetAsync<GameObject>("BackMenuObject").Task.AsUniTask().AttachExternalCancellation(cancellation);

        var (
            missionUi,
            difficultyUi,
            characterFrameUi,
            enemyFrameUi,
            submitUi,
            characterUi,
            enemyInformationUi,
            backUi) =

        await UniTask.WhenAll(
            missionObj,
            difficultyObj,
            characterFrameObj,
            enemyFrameObj,
            submitObj,
            characterObj,
            enemyInformationObj,
            backObj);

        EditUiObjects = new Dictionary<EditMenuElementType, GameObject>
        {
            {EditMenuElementType.Back, backUi},
            {EditMenuElementType.Character, characterUi},
            {EditMenuElementType.CharacterFrame, characterFrameUi},
            {EditMenuElementType.EnemyFrame, enemyFrameUi},
            {EditMenuElementType.EnemyInformation, enemyInformationUi},
            {EditMenuElementType.MissionDifficulty, difficultyUi},
            {EditMenuElementType.MissionFrame, missionUi},
            {EditMenuElementType.Submit, submitUi}
        };
 
        _isLoadedEditUis.Value = true;
    }
    public void Dispose()
    {
        _isLoadedEditUis.Dispose();
    }
}
