using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using App_Consumible.Modelos;
using App_Consumible.Servicios;

namespace App_Consumible.ViewModels;

public enum ModoEscaneoTraslado
{
    Ninguno,
    Empleado,
    Articulo
}

public class SolicitudTrasladoViewModel : INotifyPropertyChanged
{
    private readonly SapServiceLayerService _sapService;
    private readonly SapConfigService _configService;

    private AlmacenSapModel _almacenOrigen;
    private AlmacenSapModel _almacenDestino;
    private EmpleadoVentaSapModel _empleadoSeleccionado;
    private string _codigoEmpleadoInput = string.Empty;
    private ModoEscaneoTraslado _modoEscaneo = ModoEscaneoTraslado.Ninguno;
    private bool _camaraEmpleadoActiva;
    private bool _isDetectingEmpleado;
    private string _estadoEscaneoEmpleado = "Cámara de empleado apagada";
    private string _ultimoCodigoEmpleadoEscaneado;
    private DateTime _ultimaLecturaEmpleadoUtc = DateTime.MinValue;

    private string _comentarios;
    private string _codigoBusqueda;
    private decimal _cantidadNueva = 1;
    private bool _isBusy;
    private bool _camaraActiva;
    private bool _isDetecting;
    private string _estadoEscaneo = "Cámara apagada";
    private string _ultimoCodigoEscaneado;
    private DateTime _ultimaLecturaUtc = DateTime.MinValue;

    private int? _serieTraslado;

    public int? SerieTraslado
    {
        get => _serieTraslado;
        set { _serieTraslado = value; OnPropertyChanged(); }
    }

    public SolicitudTrasladoViewModel(
        SapServiceLayerService sapService,
        SapConfigService configService)
    {
        _sapService = sapService;
        _configService = configService;

        Almacenes = new ObservableCollection<AlmacenSapModel>();
        AlmacenesDestino = new ObservableCollection<AlmacenSapModel>();
        EmpleadosVenta = new ObservableCollection<EmpleadoVentaSapModel>();
        Lineas = new ObservableCollection<DetalleTrasladoModel>();

        VolverAlMenuCommand = new Command(async () => await VolverAlMenuAsync());
        AlternarCamaraEmpleadoCommand = new Command(AlternarCamaraEmpleado);
        BuscarEmpleadoCommand = new Command(async () => await BuscarEmpleadoAsync());
        CargarCatalogosCommand = new Command(async () => await CargarCatalogosAsync());
        AlternarCamaraCommand = new Command(AlternarCamaraArticulo);
        BuscarAgregarArticuloCommand = new Command(async () => await BuscarYAgregarArticuloAsync());
        EliminarLineaCommand = new Command<DetalleTrasladoModel>(linea =>
        {
            if (linea != null) Lineas.Remove(linea);
        });
        CrearSolicitudCommand = new Command(async () => await CrearSolicitudAsync());
    }

    public ObservableCollection<AlmacenSapModel> Almacenes { get; }
    public ObservableCollection<AlmacenSapModel> AlmacenesDestino { get; }
    public ObservableCollection<EmpleadoVentaSapModel> EmpleadosVenta { get; }
    public ObservableCollection<DetalleTrasladoModel> Lineas { get; }

    public AlmacenSapModel AlmacenOrigen
    {
        get => _almacenOrigen;
        set { _almacenOrigen = value; OnPropertyChanged(); }
    }

    public AlmacenSapModel AlmacenDestino
    {
        get => _almacenDestino;
        set { _almacenDestino = value; OnPropertyChanged(); }
    }

    public EmpleadoVentaSapModel EmpleadoSeleccionado
    {
        get => _empleadoSeleccionado;
        set
        {
            _empleadoSeleccionado = value;
            OnPropertyChanged();
            if (value != null)
            {
                _codigoEmpleadoInput = value.SalesEmployeeCode.ToString();
                OnPropertyChanged(nameof(CodigoEmpleadoInput));
            }
        }
    }

    public string CodigoEmpleadoInput
    {
        get => _codigoEmpleadoInput;
        set { _codigoEmpleadoInput = value; OnPropertyChanged(); }
    }

    public ModoEscaneoTraslado ModoEscaneo
    {
        get => _modoEscaneo;
        set { _modoEscaneo = value; OnPropertyChanged(); }
    }

    public bool CamaraEmpleadoActiva
    {
        get => _camaraEmpleadoActiva;
        set { _camaraEmpleadoActiva = value; OnPropertyChanged(); }
    }

    public bool IsDetectingEmpleado
    {
        get => _isDetectingEmpleado;
        set { _isDetectingEmpleado = value; OnPropertyChanged(); }
    }

    public string EstadoEscaneoEmpleado
    {
        get => _estadoEscaneoEmpleado;
        set { _estadoEscaneoEmpleado = value; OnPropertyChanged(); }
    }

    public string Comentarios
    {
        get => _comentarios;
        set { _comentarios = value; OnPropertyChanged(); }
    }

    public string CodigoBusqueda
    {
        get => _codigoBusqueda;
        set { _codigoBusqueda = value; OnPropertyChanged(); }
    }

    public decimal CantidadNueva
    {
        get => _cantidadNueva;
        set { _cantidadNueva = value; OnPropertyChanged(); }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set { _isBusy = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsNotBusy)); }
    }

    public bool IsNotBusy => !IsBusy;

    public bool CamaraActiva
    {
        get => _camaraActiva;
        set { _camaraActiva = value; OnPropertyChanged(); }
    }

    public bool IsDetecting
    {
        get => _isDetecting;
        set { _isDetecting = value; OnPropertyChanged(); }
    }

    public string EstadoEscaneo
    {
        get => _estadoEscaneo;
        set { _estadoEscaneo = value; OnPropertyChanged(); }
    }

    public ICommand VolverAlMenuCommand { get; }
    public ICommand AlternarCamaraEmpleadoCommand { get; }
    public ICommand BuscarEmpleadoCommand { get; }
    public ICommand CargarCatalogosCommand { get; }
    public ICommand AlternarCamaraCommand { get; }
    public ICommand BuscarAgregarArticuloCommand { get; }
    public ICommand EliminarLineaCommand { get; }
    public ICommand CrearSolicitudCommand { get; }

    public void CerrarCamara()
    {
        ModoEscaneo = ModoEscaneoTraslado.Ninguno;
        IsDetecting = false;
        CamaraActiva = false;
        EstadoEscaneo = "Cámara apagada";

        IsDetectingEmpleado = false;
        CamaraEmpleadoActiva = false;
        EstadoEscaneoEmpleado = "Cámara de empleado apagada";
    }

    public void CerrarCamaraEmpleado()
    {
        if (ModoEscaneo == ModoEscaneoTraslado.Empleado)
            ModoEscaneo = ModoEscaneoTraslado.Ninguno;

        IsDetectingEmpleado = false;
        CamaraEmpleadoActiva = false;
        EstadoEscaneoEmpleado = "Cámara de empleado apagada";

        if (!CamaraActiva)
        {
            IsDetecting = false;
            EstadoEscaneo = "Cámara apagada";
        }
    }

    public void CerrarCamaraArticulo()
    {
        if (ModoEscaneo == ModoEscaneoTraslado.Articulo)
            ModoEscaneo = ModoEscaneoTraslado.Ninguno;

        IsDetecting = false;
        CamaraActiva = false;
        EstadoEscaneo = "Cámara apagada";
    }

    public void AlternarCamaraEmpleado()
    {
        if (CamaraEmpleadoActiva && ModoEscaneo == ModoEscaneoTraslado.Empleado)
        {
            CerrarCamara();
            return;
        }

        CerrarCamara();
        _ultimoCodigoEmpleadoEscaneado = null;
        _ultimaLecturaEmpleadoUtc = DateTime.MinValue;
        ModoEscaneo = ModoEscaneoTraslado.Empleado;
        CamaraEmpleadoActiva = true;
        IsDetectingEmpleado = true;
        IsDetecting = true;
        EstadoEscaneoEmpleado = "Apunta al código QR o de barras del empleado...";
        EstadoEscaneo = EstadoEscaneoEmpleado;
    }

    public void AlternarCamaraArticulo()
    {
        if (CamaraActiva && ModoEscaneo == ModoEscaneoTraslado.Articulo)
        {
            CerrarCamara();
            return;
        }

        CerrarCamara();
        _ultimoCodigoEscaneado = null;
        _ultimaLecturaUtc = DateTime.MinValue;
        ModoEscaneo = ModoEscaneoTraslado.Articulo;
        CamaraActiva = true;
        IsDetecting = true;
        EstadoEscaneo = "Apunta al código QR o de barras...";
    }

    public async Task VolverAlMenuAsync()
    {
        CerrarCamara();

        var paginaActual = Application.Current?.Windows.FirstOrDefault()?.Page
                           ?? Application.Current?.MainPage;

        if (paginaActual is NavigationPage navPage)
        {
            await navPage.Navigation.PopAsync();
        }
        else if (paginaActual != null)
        {
            await paginaActual.Navigation.PopAsync();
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

        CerrarCamara();
        EstadoEscaneoEmpleado = $"Leído: {limpio}";
        EstadoEscaneo = EstadoEscaneoEmpleado;
        CodigoEmpleadoInput = limpio;

        await BuscarEmpleadoAsync();
    }

    public async Task BuscarEmpleadoAsync()
    {
        var page = Application.Current?.Windows.FirstOrDefault()?.Page
                   ?? Application.Current?.MainPage;

        if (string.IsNullOrWhiteSpace(CodigoEmpleadoInput))
            return;

        string criterio = CodigoEmpleadoInput.Trim();

        var encontrado = EmpleadosVenta.FirstOrDefault(emp =>
            emp.SalesEmployeeCode.ToString().Equals(criterio, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(emp.Display) &&
             (emp.Display.StartsWith(criterio + " ", StringComparison.OrdinalIgnoreCase) ||
              emp.Display.StartsWith(criterio + "-", StringComparison.OrdinalIgnoreCase) ||
              emp.Display.Equals(criterio, StringComparison.OrdinalIgnoreCase) ||
              emp.Display.Contains(criterio, StringComparison.OrdinalIgnoreCase))));

        if (encontrado != null)
        {
            EmpleadoSeleccionado = encontrado;
            EstadoEscaneoEmpleado = $"Seleccionado: {encontrado.Display}";
            EstadoEscaneo = EstadoEscaneoEmpleado;
        }
        else
        {
            EstadoEscaneoEmpleado = $"No encontrado: {criterio}";
            EstadoEscaneo = EstadoEscaneoEmpleado;
            if (page != null)
            {
                await page.DisplayAlert(
                    "Empleado no encontrado",
                    $"No se encontró ningún empleado de venta con '{criterio}'.",
                    "OK");
            }
        }
    }

    public async Task CargarCatalogosAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var empleadosTask = _sapService.ObtenerEmpleadosVentaAsync();
            var serieTask = ObtenerSerieTrasladoSeguroAsync();

            string? bodegaDefecto = await ObtenerBodegaPredeterminadaSeguroAsync();
            string? bodegaDestinoDefecto = await ObtenerBodegaPredeterminadadestinoSeguroAsync();

            var codigosOrigen = string.IsNullOrWhiteSpace(bodegaDefecto)
                ? null
                : bodegaDefecto.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var codigosDestino = string.IsNullOrWhiteSpace(bodegaDestinoDefecto)
                ? null
                : bodegaDestinoDefecto.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var almacenesOrigenTask = _sapService.ObtenerAlmacenesAsync(codigosOrigen);
            var almacenesDestinoTask = _sapService.ObtenerAlmacenesAsync(codigosDestino);

            await Task.WhenAll(empleadosTask, almacenesOrigenTask, almacenesDestinoTask, serieTask);

            var serieTexto = serieTask.Result;
            SerieTraslado = (!string.IsNullOrWhiteSpace(serieTexto) && int.TryParse(serieTexto.Trim(), out int serieNum))
                ? serieNum
                : null;

            Almacenes.Clear();
            foreach (var whs in almacenesOrigenTask.Result ?? Enumerable.Empty<AlmacenSapModel>())
                Almacenes.Add(whs);

            if (Almacenes.Count > 0)
                AlmacenOrigen = Almacenes[0];

            AlmacenesDestino.Clear();
            foreach (var whs in almacenesDestinoTask.Result ?? Enumerable.Empty<AlmacenSapModel>())
                AlmacenesDestino.Add(whs);

            if (AlmacenesDestino.Count > 0)
                AlmacenDestino = AlmacenesDestino[0];

            EmpleadosVenta.Clear();
            foreach (var emp in empleadosTask.Result ?? Enumerable.Empty<EmpleadoVentaSapModel>())
                EmpleadosVenta.Add(emp);
        }
        catch (Exception ex)
        {
            var page = Application.Current?.MainPage;
            if (page != null)
                await page.DisplayAlert("Error", $"No se pudieron cargar catálogos: {ex.Message}", "OK");
        }
        finally
        {
            IsBusy = false;
        }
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

        CerrarCamara();
        EstadoEscaneo = $"Leído: {limpio}";
        CodigoBusqueda = limpio;

        await BuscarYAgregarArticuloAsync();
    }

    private async Task BuscarYAgregarArticuloAsync()
    {
        var page = Application.Current?.MainPage;

        if (AlmacenOrigen == null)
        {
            if (page != null)
                await page.DisplayAlert("Aviso", "Selecciona primero el almacén de origen.", "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(CodigoBusqueda)) return;

        if (CantidadNueva <= 0)
        {
            if (page != null)
                await page.DisplayAlert("Aviso", "La cantidad debe ser mayor a cero.", "OK");
            return;
        }

        IsBusy = true;
        try
        {
            var articulo = await _sapService.ObtenerArticuloParaTrasladoAsync(
                CodigoBusqueda.Trim(),
                AlmacenOrigen.WhsCode);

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
                decimal nuevaCantidad = existente.Cantidad + CantidadNueva;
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
                    Cantidad = CantidadNueva
                });
            }

            EstadoEscaneo = $"Agregado: {articulo.ItemCode} (+{CantidadNueva})";
            CodigoBusqueda = string.Empty;
            CantidadNueva = 1;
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

    private async Task CrearSolicitudAsync()
    {
        var page = Application.Current?.MainPage;

        if (AlmacenOrigen == null || AlmacenDestino == null)
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Selecciona almacén de origen y destino.", "OK");
            return;
        }

        if (string.Equals(AlmacenOrigen.WhsCode?.Trim(), AlmacenDestino.WhsCode?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            if (page != null)
                await page.DisplayAlert("Validación", "El almacén de origen y destino no pueden ser iguales.", "OK");
            return;
        }

        if (Lineas.Count == 0)
        {
            if (page != null)
                await page.DisplayAlert("Validación", "Agrega al menos un artículo a la solicitud de traslado.", "OK");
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

            var resultado = await _sapService.CrearSolicitudTrasladoAsync(
                AlmacenOrigen.WhsCode,
                AlmacenDestino.WhsCode,
                Comentarios ?? string.Empty,
                EmpleadoSeleccionado?.SalesEmployeeCode,
                SerieTraslado,
                lineasSap);

            if (resultado.Exito)
            {
                if (page != null)
                {
                    await page.DisplayAlert(
                        "Éxito",
                        $"Solicitud creada. DocNum: {resultado.DocNum} (DocEntry: {resultado.DocEntry})",
                        "OK");
                }

                Lineas.Clear();
                Comentarios = string.Empty;
                EstadoEscaneo = "Solicitud enviada a SAP";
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

    private async Task<string?> ObtenerBodegaPredeterminadadestinoSeguroAsync()
    {
        try
        {
            return await _sapService.ObtenerBodegaPredeterminadaAsync("APPCONS", "BODEGADESTINO");
        }
        catch
        {
            return null;
        }
    }

    public event PropertyChangedEventHandler PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}