using UnityEngine;
using VContainer;

public class EditMenu_ParentView : MonoBehaviour
{
    EditMenu_ViewModel _viewModel;

    [Inject]
    public void Construct(EditMenu_ViewModel editMenu_ViewModel)
    {
        _viewModel = editMenu_ViewModel;
    }
}
