using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using ZXing.Net.Maui;
using App_Consumible.ViewModels;

namespace App_Consumible.Vistas;

public partial class SalidaMercaciasPage : ContentPage
{
    private readonly SalidaMercaciasViewModel _viewModel;
    private bool _solicitandoPermiso;
    private bool _cargandoCatalogos;

    public SalidaMercaciasPage(SalidaMercaciasViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;

        ConfigurarLector();
    }

    private void ConfigurarLector()
    {
        var opciones = new BarcodeReaderOptions
        {
            Formats = BarcodeFormat.QrCode
                    | BarcodeFormat.Code128
                    | BarcodeFormat.Code39
                    | BarcodeFormat.Ean13
                    | BarcodeFormat.Ean8
                    | BarcodeFormat.UpcA,
            AutoRotate = true,
            Multiple = false
        };

        if (BarcodeReaderView != null)
        {
            BarcodeReaderView.Options = opciones;
        }

        if (BarcodeReaderEmpleadoView != null)
        {
            BarcodeReaderEmpleadoView.Options = opciones;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            await AsegurarPermisoCamaraAsync(solicitarSiFalta: false);

            if (!_cargandoCatalogos
                && _viewModel.Almacenes.Count == 0
                && _viewModel.CargarCatalogosCommand.CanExecute(null))
            {
                _cargandoCatalogos = true;
                try
                {
                    await _viewModel.CargarCatalogosAsync();
                }
                finally
                {
                    _cargandoCatalogos = false;
                }
            }
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", $"Error al iniciar la vista: {ex.Message}", "OK");
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        ApagarCamara();
    }

    private void ApagarCamara()
    {
        if (_viewModel.CamaraActiva || _viewModel.IsDetecting)
        {
            _viewModel.CamaraActiva = false;
            _viewModel.IsDetecting = false;
            _viewModel.EstadoEscaneo = "Cámara apagada";
        }

        if (_viewModel.CamaraEmpleadoActiva || _viewModel.IsDetectingEmpleado)
        {
            _viewModel.CamaraEmpleadoActiva = false;
            _viewModel.IsDetectingEmpleado = false;
            _viewModel.EstadoEscaneoEmpleado = "Cámara apagada";
        }
    }

    private async void OnAlternarCamaraClicked(object sender, EventArgs e)
    {
        try
        {
            if (_viewModel.CamaraActiva)
            {
                _viewModel.AlternarCamaraCommand.Execute(null);
                return;
            }

            bool concedido = await AsegurarPermisoCamaraAsync(solicitarSiFalta: true);
            if (!concedido)
            {
                _viewModel.CamaraActiva = false;
                _viewModel.IsDetecting = false;
                _viewModel.EstadoEscaneo = "Permiso de cámara denegado";
                await DisplayAlert(
                    "Permiso requerido",
                    "Habilita el permiso de cámara para escanear códigos.",
                    "OK");
                return;
            }

            _viewModel.AlternarCamaraCommand.Execute(null);
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error de cámara", ex.Message, "OK");
        }
    }

    private async void OnAlternarCamaraEmpleadoClicked(object sender, EventArgs e)
    {
        try
        {
            if (_viewModel.CamaraEmpleadoActiva)
            {
                _viewModel.AlternarCamaraEmpleadoCommand.Execute(null);
                return;
            }

            bool concedido = await AsegurarPermisoCamaraAsync(solicitarSiFalta: true);
            if (!concedido)
            {
                _viewModel.CamaraEmpleadoActiva = false;
                _viewModel.IsDetectingEmpleado = false;
                _viewModel.EstadoEscaneoEmpleado = "Permiso de cámara denegado";
                await DisplayAlert(
                    "Permiso requerido",
                    "Habilita el permiso de cámara para escanear códigos.",
                    "OK");
                return;
            }

            _viewModel.AlternarCamaraEmpleadoCommand.Execute(null);
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error de cámara", ex.Message, "OK");
        }
    }

    private async Task<bool> AsegurarPermisoCamaraAsync(bool solicitarSiFalta)
    {
        if (_solicitandoPermiso)
            return await Permissions.CheckStatusAsync<Permissions.Camera>() == PermissionStatus.Granted;

        _solicitandoPermiso = true;
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (status == PermissionStatus.Granted)
                return true;

            if (solicitarSiFalta)
            {
                status = await Permissions.RequestAsync<Permissions.Camera>();
            }

            return status == PermissionStatus.Granted;
        }
        finally
        {
            _solicitandoPermiso = false;
        }
    }

    private void OnBarcodesDetected(object sender, BarcodeDetectionEventArgs e)
    {
        var primero = e.Results?.FirstOrDefault();
        if (primero == null || string.IsNullOrWhiteSpace(primero.Value)) return;

        string codigo = primero.Value;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                await _viewModel.ProcesarCodigoEscaneadoAsync(codigo);
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error al escanear", ex.Message, "OK");
            }
        });
    }

    private void OnBarcodesEmpleadoDetected(object sender, BarcodeDetectionEventArgs e)
    {
        var primero = e.Results?.FirstOrDefault();
        if (primero == null || string.IsNullOrWhiteSpace(primero.Value)) return;

        string codigo = primero.Value;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                await _viewModel.ProcesarCodigoEmpleadoEscaneadoAsync(codigo);
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error al escanear empleado", ex.Message, "OK");
            }
        });
    }
}