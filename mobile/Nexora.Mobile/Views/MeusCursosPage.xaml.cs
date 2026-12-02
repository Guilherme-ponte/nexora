using Nexora.Mobile.ViewModels;

namespace Nexora.Mobile.Views;

public partial class MeusCursosPage : ContentPage
{
    private readonly MeusCursosViewModel _vm;

    public MeusCursosPage(MeusCursosViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _vm.CarregarCommand.Execute(null);
    }
}
