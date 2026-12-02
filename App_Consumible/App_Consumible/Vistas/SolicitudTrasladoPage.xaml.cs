using System.Linq;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using ZXing.Net.Maui;
using App_Consumible.ViewModels;

namespace App_Consumible.Vistas;

public partial class SolicitudTrasladoPage : ContentPage
{
    private readonly SolicitudTrasladoViewModel _viewModel;

    public SolicitudTrasladoPage(SolicitudTrasladoViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;

        var opcionesLectura = new BarcodeReaderOptions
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
            BarcodeReaderView.Options = opcionesLectura;
        }

        if (BarcodeReaderEmpleadoView != null)
        {
            BarcodeReaderEmpleadoView.Options = opcionesLectura;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
        {
            await Permissions.RequestAsync<Permissions.Camera>();
        }

        if (_viewModel.Almacenes.Count == 0 && _viewModel.CargarCatalogosCommand.CanExecute(null))
        {
            _viewModel.CargarCatalogosCommand.Execute(null);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        _viewModel.CamaraActiva = false;
        _viewModel.IsDetecting = false;
        _viewModel.CamaraEmpleadoActiva = false;
        _viewModel.IsDetectingEmpleado = false;
    }

    private void OnBarcodesDetected(object sender, BarcodeDetectionEventArgs e)
    {
        var primero = e.Results?.FirstOrDefault();
        if (primero == null || string.IsNullOrWhiteSpace(primero.Value)) return;

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await _viewModel.ProcesarCodigoEscaneadoAsync(primero.Value);
        });
    }

    private void OnEmpleadoBarcodeDetected(object sender, BarcodeDetectionEventArgs e)
    {
        var primero = e.Results?.FirstOrDefault();
        if (primero == null || string.IsNullOrWhiteSpace(primero.Value)) return;

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (!_viewModel.IsDetectingEmpleado) return;

            _viewModel.IsDetectingEmpleado = false;
            _viewModel.CamaraEmpleadoActiva = false;
            _viewModel.CodigoEmpleadoInput = primero.Value.Trim();

            if (_viewModel.BuscarEmpleadoCommand.CanExecute(null))
            {
                await Task.Run(() => _viewModel.BuscarEmpleadoCommand.Execute(null));
            }
        });
    }
}