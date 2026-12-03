using Nexora.Mobile.ViewModels;

namespace Nexora.Mobile.Views;

public partial class CatalogoPage : ContentPage
{
    private readonly CatalogoViewModel _vm;

    public CatalogoPage(CatalogoViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_vm.Cursos.Count == 0) _vm.CarregarCommand.Execute(null);
    }
}
