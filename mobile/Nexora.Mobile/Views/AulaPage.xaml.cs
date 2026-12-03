using Nexora.Mobile.ViewModels;

namespace Nexora.Mobile.Views;

public partial class AulaPage : ContentPage
{
    private readonly AulaViewModel _vm;

    public AulaPage(AulaViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
