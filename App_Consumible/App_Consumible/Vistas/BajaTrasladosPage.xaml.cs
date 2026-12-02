using Microsoft.Maui.Controls;
using App_Consumible.ViewModels;

namespace App_Consumible.Vistas;

public partial class BajaTrasladosPage : ContentPage
{
    private readonly BajaTrasladosViewModel _viewModel;

    public BajaTrasladosPage(BajaTrasladosViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_viewModel.Lineas.Count == 0 && _viewModel.CargarDatosCommand.CanExecute(null))
        {
            await _viewModel.CargarDatosAsync();
        }
    }
}