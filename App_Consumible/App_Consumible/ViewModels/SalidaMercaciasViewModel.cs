using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using App_Consumible.Modelos;
using App_Consumible.Servicios;

namespace App_Consumible.ViewModels;

public class SalidaMercaciasViewModel : INotifyPropertyChanged
{
    private readonly SapServiceLayerService _sapService;

    private AlmacenSapModel? _almacenSalida;
    private EmpleadoVentaSapModel? _empleadoSeleccionado;
    private string? _codigoEmpleadoBusqueda;
    private string? _comentarios;
    private string? _codigoBusqueda;
    private string? _cantidadNueva = string.Empty;
    private bool _isBusy;
    private bool _camaraActiva;
    private bool _isDetecting;
    private string _estadoEscaneo = "Cámara apagada";
    private bool _camaraEmpleadoActiva;
    private bool _isDetectingEmpleado;
    private string _estadoEscaneoEmpleado = "Cámara apagada";
    private string? _ultimoCodigoEscaneado;
    private DateTime _ultimaLecturaUtc = DateTime.MinValue;
    private string? _ultimoCodigoEmpleadoEscaneado;
    private DateTime _ultimaLecturaEmpleadoUtc = DateTime.MinValue;
    private string? _cuentaContable;

    public event Action? EnfocarCantidadSolicitado;

    public SalidaMercaciasViewModel(SapServiceLayerService sapService)
    {
        _sapService = sapService;
        Almacenes = new ObservableCollection<AlmacenSapModel>();
        EmpleadosVenta = new ObservableCollection<EmpleadoVentaSapModel>();
        Lineas = new ObservableCollection<DetalleTrasladoModel>();

        CargarCatalogosCommand = new Command(async () => await CargarCatalogosAsync());
        AlternarCamaraCommand = new Command(() =>
        {
            if (!CamaraActiva && CamaraEmpleadoActiva)
            {
                CamaraEmpleadoActiva = false;
                IsDetectingEmpleado = false;
                EstadoEscaneoEmpleado = "Cámara apagada";
            }

            CamaraActiva = !CamaraActiva;
            IsDetecting = CamaraActiva;
            EstadoEscaneo = CamaraActiva
                ? "Apunta al código QR o de barras..."
                : "Cámara apagada";
        });
        AlternarCamaraEmpleadoCommand = new Command(() =>
        {
            if (!CamaraEmpleadoActiva && CamaraActiva)
            {
                CamaraActiva = false;
                IsDetecting = false;
                EstadoEscaneo = "Cámara apagada";
            }

            CamaraEmpleadoActiva = !CamaraEmpleadoActiva;
            IsDetectingEmpleado = CamaraEmpleadoActiva;
            EstadoEscaneoEmpleado = CamaraEmpleadoActiva
                ? "Apunta al código o QR del empleado..."
                : "Cámara apagada";
        });
        BuscarSeleccionarEmpleadoCommand = new Command(async () => await BuscarYSeleccionarEmpleadoAsync());
        RegistrarCodigoArticuloEnterCommand = new Command(async () => await ProcesarEnterCodigoArticuloAsync());
        BuscarAgregarArticuloCommand = new Command(async () => await BuscarYAgregarArticuloAsync());
        EliminarLineaCommand = new Command<DetalleTrasladoModel>(linea =>
        {
            if (linea != null)
                Lineas.Remove(linea);
        });
        CrearSalidaCommand = new Command(async () => await CrearSalidaAsync());
        VolverMenuCommand = new Command(async () => await VolverMenuAsync());
    }

    public ObservableCollection<AlmacenSapModel> Almacenes { get; }
    public ObservableCollection<EmpleadoVentaSapModel> EmpleadosVenta { get; }
    public ObservableCollection<DetalleTrasladoModel> Lineas { get; }

    public string? CuentaContable
    {
        get => _cuentaContable;
        set
        {
            if (_cuentaContable != value)
            {
                _cuentaContable = value;
                OnPropertyChanged();
            }
        }
    }

    public AlmacenSapModel? AlmacenSalida
    {
        get => _almacenSalida;
        set
        {
            if (_almacenSalida != value)
            {
                _almacenSalida = value;
                OnPropertyChanged();
            }
        }
    }

    public EmpleadoVentaSapModel? EmpleadoSeleccionado
    {
        get => _empleadoSeleccionado;
        set
        {
            if (_empleadoSeleccionado != value)
            {
                _empleadoSeleccionado = value;
                OnPropertyChanged();
            }
        }
    }

    public string? CodigoEmpleadoBusqueda
    {
        get => _codigoEmpleadoBusqueda;
        set
        {
            if (_codigoEmpleadoBusqueda != value)
            {
                _codigoEmpleadoBusqueda = value;
                OnPropertyChanged();
            }
        }
    }

    public string? Comentarios
    {
        get => _comentarios;
        set
        {
            if (_comentarios != value)
            {
                _comentarios = value;
                OnPropertyChanged();
            }
        }
    }

    public string? CodigoBusqueda
    {
        get => _codigoBusqueda;
        set
        {
            if (_codigoBusqueda != value)
            {
                _codigoBusqueda = value;
                OnPropertyChanged();
            }
        }
    }

    public string? CantidadNueva
    {
        get => _cantidadNueva;
        set
        {
            if (_cantidadNueva != value)
            {
                _cantidadNueva = value;
                OnPropertyChanged();
            }
        }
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

    public bool CamaraActiva
    {
        get => _camaraActiva;
        set
        {
            if (_camaraActiva != value)
            {
                _camaraActiva = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsDetecting
    {
        get => _isDetecting;
        set
        {
            if (_isDetecting != value)
            {
                _isDetecting = value;
                OnPropertyChanged();
            }
        }
    }

    public string EstadoEscaneo
    {
        get => _estadoEscaneo;
        set
        {
            if (_estadoEscaneo != value)
            {
                _estadoEscaneo = value;
                OnPropertyChanged();
            }
        }
    }

    public bool CamaraEmpleadoActiva
    {
        get => _camaraEmpleadoActiva;
        set
        {
            if (_camaraEmpleadoActiva != value)
            {
                _camaraEmpleadoActiva = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsDetectingEmpleado
    {
        get => _isDetectingEmpleado;
        set
        {
            if (_isDetectingEmpleado != value)
            {
                _isDetectingEmpleado = value;
                OnPropertyChanged();
            }
        }
    }

    public string EstadoEscaneoEmpleado
    {
        get => _estadoEscaneoEmpleado;
        set
        {
            if (_estadoEscaneoEmpleado != value)
            {
                _estadoEscaneoEmpleado = value;
                OnPropertyChanged();
            }
        }
    }

    public ICommand CargarCatalogosCommand { get; }
    public ICommand AlternarCamaraCommand { get; }
    public ICommand AlternarCamaraEmpleadoCommand { get; }
    public ICommand BuscarSeleccionarEmpleadoCommand { get; }
    public ICommand RegistrarCodigoArticuloEnterCommand { get; }
    public ICommand BuscarAgregarArticuloCommand { get; }
    public ICommand EliminarLineaCommand { get; }
    public ICommand CrearSalidaCommand { get; }
    public ICommand VolverMenuCommand { get; }

    private static bool TryParseCantidadPositiva(string? texto, out decimal cantidad)
    {
        cantidad = 0;
        if (string.IsNullOrWhiteSpace(texto))
            return false;

        string normalizado = texto.Trim().Replace(',', '.');
        return decimal.TryParse(
                   normalizado,
                   NumberStyles.Number,
                   CultureInfo.InvariantCulture,
                   out cantidad)
               && cantidad > 0;
    }

    private async Task ProcesarEnterCodigoArticuloAsync()
    {
        var page = GetCurrentPage();

        if (AlmacenSalida == null)
        {
            if (page != null)
                await page.DisplayAlert("Aviso", "Selecciona primero el almacén de salida.", "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(CodigoBusqueda))
        {
            EnfocarCantidadSolicitado?.Invoke();
            return;
        }

        if (!TryParseCantidadPositiva(CantidadNueva, out _))
        {
            EnfocarCantidadSolicitado?.Invoke();
            return;
        }

        await BuscarYAgregarArticuloAsync();
    }

    public async Task CargarCatalogosAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var empleadosTask = _sapService.ObtenerEmpleadosVentaAsync();
            var cuentaDefectoTask = ObtenerCuentaPredeterminadaSeguroAsync();
            string? bodegaDefecto = await ObtenerBodegaPredeterminadaSeguroAsync();

            var codigosDefecto = string.IsNullOrWhiteSpace(bodegaDefecto)
                ? null
                : bodegaDefecto.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var almacenesFiltrados = await _sapService.ObtenerAlmacenesAsync(codigosDefecto);
            var empleados = await empleadosTask;
            string? cuentaDefecto = await cuentaDefectoTask;

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                AlmacenSalida = null;

                Almacenes.Clear();
                foreach (var whs in almacenesFiltrados)
                    Almacenes.Add(whs);

                EmpleadosVenta.Clear();
                foreach (var emp in empleados)
                    EmpleadosVenta.Add(emp);

                if (Almacenes.Count > 0)
                {
                    AlmacenSalida = Almacenes.FirstOrDefault(a =>
                        codigosDefecto is not null &&
                        codigosDefecto.Any(cod => string.Equals(a.WhsCode?.Trim(), cod, StringComparison.OrdinalIgnoreCase)))
                        ?? Almacenes.First();
                }

                if (!string.IsNullOrWhiteSpace(cuentaDefecto))
                {
                    CuentaContable = cuentaDefecto;
                }
            });
        }
        catch (Exception ex)
        {
            var page = GetCurrentPage();
            if (page != null)
                await page.DisplayAlert("Error", $"No se pudieron cargar catálogos: {ex.Message}", "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<string?> ObtenerBodegaPredeterminadaSeguroAsync()
    {
        try
        {
            return await _sapService.ObtenerBodegaPredeterminadaAsync("APPCONS", "BODEGA");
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

    public async Task ProcesarCodigoEmpleadoEscaneadoAsync(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return;

        string limpio = codigo.Trim();
        var ahora = DateTime.UtcNow;

        if (limpio == _ultimoCodigoEmpleadoEscaneado && (ahora - _ultimaLecturaEmpleadoUtc).TotalSeconds < 1.5)
            return;

        _ultimoCodigoEmpleadoEscaneado = limpio;
        _ultimaLecturaEmpleadoUtc = ahora;

        IsDetectingEmpleado = false;
        CamaraEmpleadoActiva = false;
        EstadoEscaneoEmpleado = $"Leído: {limpio}";
        CodigoEmpleadoBusqueda = limpio;

        await BuscarYSeleccionarEmpleadoAsync();
    }

    private async Task BuscarYSeleccionarEmpleadoAsync()
    {
        var page = GetCurrentPage();
        string? criterioRaw = CodigoEmpleadoBusqueda?.Trim();

        if (string.IsNullOrWhiteSpace(criterioRaw))
        {
            if (EmpleadoSeleccionado != null)
            {
                EstadoEscaneoEmpleado = $"Seleccionado: {EmpleadoSeleccionado.Display}";
            }
            return;
        }

        var encontrado = EmpleadosVenta.FirstOrDefault(e =>
            e.SalesEmployeeCode.ToString().Equals(criterioRaw, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(e.Display) && e.Display.Contains(criterioRaw, StringComparison.OrdinalIgnoreCase)));

        if (encontrado == null)
        {
            EstadoEscaneoEmpleado = $"Empleado no encontrado: {criterioRaw}";
            if (page != null)
                await page.DisplayAlert("No encontrado", "No existe un empleado de venta con ese código o referencia.", "OK");
            return;
        }

        EmpleadoSeleccionado = encontrado;
        EstadoEscaneoEmpleado = $"Seleccionado: {encontrado.Display}";
    }

    public async Task ProcesarCodigoEscaneadoAsync(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return;

        string limpio = codigo.Trim();
        var ahora = DateTime.UtcNow;

        if (limpio == _ultimoCodigoEscaneado && (ahora - _ultimaLecturaUtc).TotalSeconds < 1.5)
            return;

        _ultimoCodigoEscaneado = limpio;
        _ultimaLecturaUtc = ahora;

        IsDetecting = false;
        CamaraActiva = false;
        EstadoEscaneo = $"Leído: {limpio}";
        CodigoBusqueda = limpio;

        if (!TryParseCantidadPositiva(CantidadNueva, out _))
        {
            EnfocarCantidadSolicitado?.Invoke();
            return;
        }

        await BuscarYAgregarArticuloAsync();
    }

    private async Task BuscarYAgregarArticuloAsync()
    {
        var page = GetCurrentPage();

        if (AlmacenSalida == null)
        {
            if (page != null)
                await page.DisplayAlert("Aviso", "Selecciona primero el almacén de salida.", "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(CodigoBusqueda))
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Ingresa o escanea el código del artículo.", "OK");
            return;
        }

        if (!TryParseCantidadPositiva(CantidadNueva, out decimal cantidadIngresada))
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Ingresa una cantidad válida mayor a cero; no se permiten valores en blanco.", "OK");
            EnfocarCantidadSolicitado?.Invoke();
            return;
        }

        IsBusy = true;
        try
        {
            var articulo = await _sapService.ObtenerArticuloParaTrasladoAsync(
                CodigoBusqueda.Trim(),
                AlmacenSalida.WhsCode);

            if (articulo == null)
            {
                EstadoEscaneo = $"No encontrado en SAP: {CodigoBusqueda.Trim()}";
                if (page != null)
                    await page.DisplayAlert("No encontrado", "No existe el artículo con ese código, QR o código de barras.", "OK");
                return;
            }

            var existente = Lineas.FirstOrDefault(l => l.ItemCode == articulo.ItemCode);
            if (existente != null)
            {
                decimal nuevaCantidad = existente.Cantidad + cantidadIngresada;
                int idx = Lineas.IndexOf(existente);
                Lineas[idx] = new DetalleTrasladoModel
                {
                    ItemCode = existente.ItemCode,
                    ItemName = existente.ItemName,
                    StockDisponible = existente.StockDisponible,
                    Cantidad = nuevaCantidad
                };
            }
            else
            {
                Lineas.Add(new DetalleTrasladoModel
                {
                    ItemCode = articulo.ItemCode,
                    ItemName = articulo.ItemName,
                    StockDisponible = articulo.CantidadEnAlmacen,
                    Cantidad = cantidadIngresada
                });
            }

            EstadoEscaneo = $"Agregado: {articulo.ItemCode} (+{cantidadIngresada})";
            CodigoBusqueda = string.Empty;
            CantidadNueva = string.Empty;
        }
        catch (Exception ex)
        {
            EstadoEscaneo = "Error al consultar artículo";
            if (page != null)
                await page.DisplayAlert("Error", ex.Message, "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CrearSalidaAsync()
    {
        var page = GetCurrentPage();

        if (AlmacenSalida == null)
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Selecciona el almacén de salida.", "OK");
            return;
        }

        if (EmpleadoSeleccionado == null)
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Selecciona el empleado de venta.", "OK");
            return;
        }

        if (Lineas.Count == 0)
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Agrega al menos un artículo a la salida.", "OK");
            return;
        }

        IsBusy = true;
        try
        {
            var lineasSap = Lineas.Select(l => new DetalleTrasladoModel
            {
                ItemCode = l.ItemCode,
                Cantidad = l.Cantidad
            }).ToList();

            var resultado = await _sapService.CrearSalidaMercanciasAsync(
                AlmacenSalida.WhsCode,
                Comentarios ?? string.Empty,
                EmpleadoSeleccionado.SalesEmployeeCode,
                CuentaContable,
                lineasSap);

            if (resultado.Exito)
            {
                if (page != null)
                {
                    await page.DisplayAlert(
                        "Éxito",
                        $"Salida de mercancías creada. DocNum: {resultado.DocNum} (DocEntry: {resultado.DocEntry})",
                        "OK");
                }

                Lineas.Clear();
                Comentarios = string.Empty;
                CantidadNueva = string.Empty;
                EstadoEscaneo = "Salida registrada en SAP";
            }
            else
            {
                if (page != null)
                    await page.DisplayAlert("Error SAP", resultado.Error, "OK");
            }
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

    private async Task VolverMenuAsync()
    {
        if (IsBusy)
            return;

        if (CamaraActiva || IsDetecting)
        {
            CamaraActiva = false;
            IsDetecting = false;
            EstadoEscaneo = "Cámara apagada";
        }

        if (CamaraEmpleadoActiva || IsDetectingEmpleado)
        {
            CamaraEmpleadoActiva = false;
            IsDetectingEmpleado = false;
            EstadoEscaneoEmpleado = "Cámara apagada";
        }

        if (Shell.Current != null)
        {
            await Shell.Current.GoToAsync("..");
            return;
        }

        var page = GetCurrentPage();
        if (page?.Navigation != null)
        {
            await page.Navigation.PopAsync();
        }
    }

    private static Page? GetCurrentPage() =>
        Application.Current?.Windows.FirstOrDefault()?.Page
        ?? Application.Current?.MainPage;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}