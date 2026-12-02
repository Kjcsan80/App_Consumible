using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using App_Consumible.Modelos;
using App_Consumible.Servicios;

namespace App_Consumible.ViewModels;

public class BajaTrasladosViewModel : INotifyPropertyChanged
{
    private readonly SapServiceLayerService _sapService;

    private string? _seriesConfiguradas;
    private string? _comentarios = "Baja de artículos de transferencia según stock actual";
    private string? _cuentaContable;
    private bool _isBusy;

    public BajaTrasladosViewModel(SapServiceLayerService sapService)
    {
        _sapService = sapService;
        Lineas = new ObservableCollection<BajaTrasladoLineaModel>();

        CargarDatosCommand = new Command(async () => await CargarDatosAsync());
        DarDeBajaCommand = new Command(async () => await DarDeBajaAsync());
        VolverMenuCommand = new Command(async () => await VolverMenuAsync());
    }

    public ObservableCollection<BajaTrasladoLineaModel> Lineas { get; }

    public string? SeriesConfiguradas
    {
        get => _seriesConfiguradas;
        set { if (_seriesConfiguradas != value) { _seriesConfiguradas = value; OnPropertyChanged(); } }
    }

    public string? Comentarios
    {
        get => _comentarios;
        set { if (_comentarios != value) { _comentarios = value; OnPropertyChanged(); } }
    }

    public string? CuentaContable
    {
        get => _cuentaContable;
        set { if (_cuentaContable != value) { _cuentaContable = value; OnPropertyChanged(); } }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy != value)
            {
                _isBusy = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotBusy));
            }
        }
    }

    public bool IsNotBusy => !IsBusy;

    public ICommand CargarDatosCommand { get; }
    public ICommand DarDeBajaCommand { get; }
    public ICommand VolverMenuCommand { get; }

    private async Task<string?> ObtenerSerieTrasladoSeguroAsync()
    {
        try
        {
            return await _sapService.ObtenerBodegaPredeterminadaAsync("APPCONS", "SERIETRASLADO");
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> ObtenerCuentaPredeterminadaSeguroAsync()
    {
        try
        {
            return await _sapService.ObtenerCuentaPredeterminadaAsync("APPCONS", "CUENTA");
        }
        catch
        {
            return null;
        }
    }

    public async Task CargarDatosAsync()
    {
        if (IsBusy) return;
        IsBusy = true;

        try
        {
            string? serieParam = await ObtenerSerieTrasladoSeguroAsync();
            string? cuentaDef = await ObtenerCuentaPredeterminadaSeguroAsync();
            var empleados = await _sapService.ObtenerEmpleadosVentaAsync();
            var mapaEmpleados = empleados.ToDictionary(e => e.SalesEmployeeCode, e => e.Display);

            var seriesLista = string.IsNullOrWhiteSpace(serieParam)
                ? Array.Empty<string>()
                : serieParam.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var itemsTransferencia = seriesLista.Length > 0
                ? await _sapService.ObtenerLineasTransferenciaPorSeriesAsync(seriesLista)
                : new List<BajaTrasladoLineaModel>();

            // Solo mostrar ítems que tengan stock disponible (> 0)
            var itemsConStock = itemsTransferencia
                .Where(item => item.StockActual > 0)
                .ToList();

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                SeriesConfiguradas = serieParam ?? "No configurada";
                if (!string.IsNullOrWhiteSpace(cuentaDef))
                    CuentaContable = cuentaDef;

                Lineas.Clear();
                foreach (var item in itemsConStock)
                {
                    if (item.EmpleadoCode.HasValue && mapaEmpleados.TryGetValue(item.EmpleadoCode.Value, out var nombre))
                    {
                        item.EmpleadoNombre = nombre;
                    }
                    Lineas.Add(item);
                }
            });
        }
        catch (Exception ex)
        {
            var page = GetCurrentPage();
            if (page != null)
                await page.DisplayAlert("Error", $"No se pudieron cargar transferencias: {ex.Message}", "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }


    private async Task DarDeBajaAsync()
    {
        var page = GetCurrentPage();
        var seleccionadas = Lineas.Where(l => l.Seleccionada && l.StockActual > 0).ToList();

        if (seleccionadas.Count == 0)
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Selecciona al menos una línea con stock disponible para dar de baja.", "OK");
            return;
        }

        IsBusy = true;
        try
        {
            var grupos = seleccionadas.GroupBy(l => new
            {
                Almacen = l.WarehouseCode,
                Empleado = l.EmpleadoCode ?? 0
            });

            var creados = new List<string>();

            foreach (var grupo in grupos)
            {
                var lineasSap = grupo.Select(l => new DetalleTrasladoModel
                {
                    ItemCode = l.ItemCode,
                    Cantidad = l.CantidadTransferencia
                }).ToList();

                var res = await _sapService.CrearSalidaMercanciasAsync(
                    grupo.Key.Almacen,
                    Comentarios ?? string.Empty,
                    grupo.Key.Empleado,
                    CuentaContable,
                    lineasSap);

                if (!res.Exito)
                {
                    if (page != null)
                        await page.DisplayAlert("Error SAP", res.Error, "OK");
                    return;
                }

                // Actualizar U_SalidaMerca = "S" en cada transferencia de este grupo
                var docEntriesTransferencia = grupo
                    .Select(l => l.DocEntryTraslado)
                    .Where(id => id > 0)
                    .Distinct()
                    .ToList();

                foreach (var docEntryTraslado in docEntriesTransferencia)
                {
                    var patchRes = await _sapService.MarcarTransferenciaSalidaMercanciaAsync(docEntryTraslado, "S");
                    if (!patchRes.Exito)
                    {
                        if (page != null)
                            await page.DisplayAlert("Error SAP", patchRes.Error, "OK");
                        return;
                    }
                }

                creados.Add($"DocNum {res.DocNum} (Emp: {grupo.Key.Empleado}, Alm: {grupo.Key.Almacen})");
            }

            if (page != null)
            {
                await page.DisplayAlert(
                    "Baja completada",
                    "Salidas de mercancías generadas:\n" + string.Join("\n", creados),
                    "OK");
            }

            foreach (var item in seleccionadas)
                Lineas.Remove(item);
        }
        catch (Exception ex)
        {
            if (page != null)
                await page.DisplayAlert("Error", ex.Message, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    //private async Task DarDeBajaAsync()
    //{
    //    var page = GetCurrentPage();
    //    var seleccionadas = Lineas.Where(l => l.Seleccionada && l.StockActual > 0).ToList();

    //    if (seleccionadas.Count == 0)
    //    {
    //        if (page != null)
    //            await page.DisplayAlert("Validación", "Selecciona al menos una línea con stock disponible para dar de baja.", "OK");
    //        return;
    //    }

    //    IsBusy = true;
    //    try
    //    {
    //        var grupos = seleccionadas.GroupBy(l => new
    //        {
    //            Almacen = l.WarehouseCode,
    //            Empleado = l.EmpleadoCode ?? 0
    //        });

    //        var creados = new List<string>();

    //        foreach (var grupo in grupos)
    //        {
    //            var lineasSap = grupo.Select(l => new DetalleTrasladoModel
    //            {
    //                ItemCode = l.ItemCode,
    //                Cantidad = l.StockActual
    //            }).ToList();

    //            var res = await _sapService.CrearSalidaMercanciasAsync(
    //                grupo.Key.Almacen,
    //                Comentarios ?? string.Empty,
    //                grupo.Key.Empleado,
    //                CuentaContable,
    //                lineasSap);

    //            if (!res.Exito)
    //            {
    //                if (page != null)
    //                    await page.DisplayAlert("Error SAP", res.Error, "OK");
    //                return;
    //            }

    //            creados.Add($"DocNum {res.DocNum} (Emp: {grupo.Key.Empleado}, Alm: {grupo.Key.Almacen})");
    //        }

    //        if (page != null)
    //        {
    //            await page.DisplayAlert(
    //                "Baja completada",
    //                "Salidas de mercancías generadas:\n" + string.Join("\n", creados),
    //                "OK");
    //        }

    //        foreach (var item in seleccionadas)
    //            Lineas.Remove(item);
    //    }
    //    catch (Exception ex)
    //    {
    //        if (page != null)
    //            await page.DisplayAlert("Error", ex.Message, "OK");
    //    }
    //    finally
    //    {
    //        IsBusy = false;
    //    }
    //}

    private async Task VolverMenuAsync()
    {
        if (IsBusy) return;

        if (Shell.Current != null)
        {
            await Shell.Current.GoToAsync("..");
            return;
        }

        var page = GetCurrentPage();
        if (page?.Navigation != null)
            await page.Navigation.PopAsync();
    }

    private static Page? GetCurrentPage() =>
        Application.Current?.Windows.FirstOrDefault()?.Page
        ?? Application.Current?.MainPage;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}