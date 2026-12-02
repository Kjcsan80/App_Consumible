using App_Consumible.Servicios;
using App_Consumible.Vistas;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;

namespace App_Consumible.ViewModels;

public partial class MenuPrincipalViewModel : ObservableObject
{
    private readonly SapServiceLayerService _sapService;
    private readonly IServiceProvider _serviceProvider;

    [ObservableProperty]
    private string sociedad = string.Empty;

    [ObservableProperty]
    private string usuario = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    public bool IsNotBusy => !IsBusy;

    public MenuPrincipalViewModel(
        SapServiceLayerService sapService,
        IServiceProvider serviceProvider)
    {
        _sapService = sapService;
        _serviceProvider = serviceProvider;
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNotBusy));
    }

    [RelayCommand]
    private async Task IrASalidaMercanciasAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var salidaPage = _serviceProvider.GetRequiredService<SalidaMercaciasPage>();
            await NavegarAPaginaAsync(salidaPage);
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Error", $"No se pudo abrir Salida de Mercancías: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task IrASolicitudTrasladoAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var trasladoPage = _serviceProvider.GetRequiredService<SolicitudTrasladoPage>();
            await NavegarAPaginaAsync(trasladoPage);
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Error", $"No se pudo abrir Solicitud de Traslado: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task IrABajaTrasladosAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var bajaPage = _serviceProvider.GetRequiredService<BajaTrasladosPage>();
            await NavegarAPaginaAsync(bajaPage);
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Error", $"No se pudo abrir Baja por Transferencia: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CerrarSesionAsync()
    {
        if (IsBusy) return;

        var paginaActual = ObtenerPaginaActual();
        if (paginaActual == null) return;

        bool confirmar = await paginaActual.DisplayAlert(
            "Cerrar sesión",
            "¿Deseas salir de la sesión actual en SAP B1?",
            "Sí, salir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            IsBusy = true;
            // Descomenta si tu servicio implementa LogoutAsync():
            // await _sapService.LogoutAsync();

            await paginaActual.Navigation.PopToRootAsync();
        }
        catch (Exception ex)
        {
            await MostrarAlertaAsync("Aviso", $"Error al cerrar sesión: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static Page? ObtenerPaginaActual()
    {
        return Application.Current?.Windows.FirstOrDefault()?.Page
               ?? Application.Current?.MainPage;
    }

    private static async Task NavegarAPaginaAsync(Page destino)
    {
        var paginaActual = ObtenerPaginaActual();
        if (paginaActual is NavigationPage navPage)
        {
            await navPage.Navigation.PushAsync(destino);
        }
        else if (paginaActual != null)
        {
            await paginaActual.Navigation.PushAsync(destino);
        }
    }

    private static async Task MostrarAlertaAsync(string titulo, string mensaje)
    {
        var paginaActual = ObtenerPaginaActual();
        if (paginaActual != null)
        {
            await paginaActual.DisplayAlert(titulo, mensaje, "OK");
        }
    }
}