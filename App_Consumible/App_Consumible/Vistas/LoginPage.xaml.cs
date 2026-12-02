using Microsoft.Maui.Controls;
using App_Consumible.ViewModels;

namespace App_Consumible.Vistas;

public partial class LoginPage : ContentPage
{
    public LoginPage(LoginViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (BindingContext is LoginViewModel vm)
        {
            await vm.CargarConfiguracionYPreferenciasAsync();
        }
    }
}