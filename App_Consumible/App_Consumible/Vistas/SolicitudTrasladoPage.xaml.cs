using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;
using App_Consumible.ViewModels;

namespace App_Consumible.Vistas;

public partial class SolicitudTrasladoPage : ContentPage
{
    private readonly SolicitudTrasladoViewModel _viewModel;
    private bool _solicitandoPermiso;

    public SolicitudTrasladoPage(SolicitudTrasladoViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;

        if (BarcodeReaderView != null)
        {
            BarcodeReaderView.Options = new BarcodeReaderOptions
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
        }

        ActualizarVisibilidadCamara();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            ApagarVisorNativo();
            _viewModel.CerrarCamara();
            ActualizarVisibilidadCamara();

            await AsegurarPermisoCamaraAsync(solicitarSiFalta: false);

            if (_viewModel.Almacenes.Count == 0 && _viewModel.CargarCatalogosCommand.CanExecute(null))
            {
                _viewModel.CargarCatalogosCommand.Execute(null);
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

        ApagarVisorNativo();
        _viewModel.CerrarCamara();
        ActualizarVisibilidadCamara();
    }

    protected override bool OnBackButtonPressed()
    {
        ApagarVisorNativo();
        _viewModel.CerrarCamara();
        ActualizarVisibilidadCamara();
        return base.OnBackButtonPressed();
    }

    private void ActualizarVisibilidadCamara()
    {
        bool visible = _viewModel.CamaraActiva || _viewModel.CamaraEmpleadoActiva;
        if (CamaraContenedor != null)
            CamaraContenedor.IsVisible = visible;
    }

    private void ApagarVisorNativo()
    {
        if (BarcodeReaderView != null)
        {
            BarcodeReaderView.IsDetecting = false;
            BarcodeReaderView.IsEnabled = false;
        }
    }

    private async Task RearmarVisorAsync(Func<bool> estaActiva)
    {
        if (BarcodeReaderView == null) return;

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            BarcodeReaderView.IsDetecting = false;
            BarcodeReaderView.IsEnabled = false;
            ActualizarVisibilidadCamara();
        });

        await Task.Delay(300);

        if (!estaActiva())
        {
            ActualizarVisibilidadCamara();
            return;
        }

        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            ActualizarVisibilidadCamara();
            BarcodeReaderView.IsEnabled = true;
            BarcodeReaderView.IsDetecting = true;

            if (MainScrollView != null && CamaraContenedor != null)
            {
                await MainScrollView.ScrollToAsync(CamaraContenedor, ScrollToPosition.MakeVisible, true);
            }
        });
    }

    private async void OnAlternarCamaraClicked(object? sender, EventArgs e)
    {
        try
        {
            if (_viewModel.CamaraActiva && _viewModel.ModoEscaneo == ModoEscaneoTraslado.Articulo)
            {
                ApagarVisorNativo();
                _viewModel.CerrarCamara();
                ActualizarVisibilidadCamara();
                return;
            }

            if (!await AsegurarPermisoCamaraAsync(solicitarSiFalta: true))
            {
                ApagarVisorNativo();
                _viewModel.CerrarCamara();
                ActualizarVisibilidadCamara();
                await DisplayAlert("Permiso requerido", "Habilita el permiso de cámara para escanear códigos.", "OK");
                return;
            }

            ApagarVisorNativo();
            _viewModel.AlternarCamaraArticulo();
            _viewModel.EstadoEscaneo = $"Abriendo... Activa={_viewModel.CamaraActiva}, Det={_viewModel.IsDetecting}";
            await RearmarVisorAsync(() => _viewModel.CamaraActiva && _viewModel.ModoEscaneo == ModoEscaneoTraslado.Articulo);
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error de cámara", ex.ToString(), "OK");
        }
    }

    private async void OnAlternarCamaraEmpleadoClicked(object? sender, EventArgs e)
    {
        try
        {
            if (_viewModel.CamaraEmpleadoActiva && _viewModel.ModoEscaneo == ModoEscaneoTraslado.Empleado)
            {
                ApagarVisorNativo();
                _viewModel.CerrarCamara();
                ActualizarVisibilidadCamara();
                return;
            }

            if (!await AsegurarPermisoCamaraAsync(solicitarSiFalta: true))
            {
                ApagarVisorNativo();
                _viewModel.CerrarCamara();
                ActualizarVisibilidadCamara();
                await DisplayAlert("Permiso requerido", "Habilita el permiso de cámara para escanear códigos.", "OK");
                return;
            }

            ApagarVisorNativo();
            _viewModel.AlternarCamaraEmpleado();
            await RearmarVisorAsync(() => _viewModel.CamaraEmpleadoActiva && _viewModel.ModoEscaneo == ModoEscaneoTraslado.Empleado);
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

        string codigo = primero.Value.Trim();
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                if (!_viewModel.IsDetecting || _viewModel.ModoEscaneo == ModoEscaneoTraslado.Ninguno)
                    return;

                var modo = _viewModel.ModoEscaneo;
                ApagarVisorNativo();
                _viewModel.CerrarCamara();
                ActualizarVisibilidadCamara();

                if (modo == ModoEscaneoTraslado.Empleado)
                {
                    await _viewModel.ProcesarCodigoEmpleadoEscaneadoAsync(codigo);
                }
                else if (modo == ModoEscaneoTraslado.Articulo)
                {
                    await _viewModel.ProcesarCodigoEscaneadoAsync(codigo);
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error al escanear", ex.Message, "OK");
            }
        });
    }
}