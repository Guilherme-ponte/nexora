using Nexora.Mobile.ViewModels;

namespace Nexora.Mobile.Views;

public partial class CursoPage : ContentPage
{
    private readonly CursoViewModel _vm;

    public CursoPage(CursoViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
