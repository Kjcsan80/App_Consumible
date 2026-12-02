using App_Consumible.ViewModels;

namespace App_Consumible.Vistas;

public partial class MenuPrincipalPage : ContentPage
{
    public MenuPrincipalPage(MenuPrincipalViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}