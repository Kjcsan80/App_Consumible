using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace App_Consumible.Modelos;

public class BajaTrasladoLineaModel : INotifyPropertyChanged
{
    private bool _seleccionada = true;
    private int? _empleadoCode;
    private string? _empleadoNombre;
    private decimal _stockActual;

    public bool Seleccionada
    {
        get => _seleccionada;
        set { if (_seleccionada != value) { _seleccionada = value; OnPropertyChanged(); } }
    }

    public int DocEntryTraslado { get; set; }
    public int DocNumTraslado { get; set; }
    public int? SerieTraslado { get; set; }
    public string WarehouseCode { get; set; } = string.Empty;
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;

    /// <summary>
    /// Cantidad registrada originalmente en la línea de transferencia.
    /// </summary>
    public decimal CantidadTransferencia { get; set; }

    /// <summary>
    /// Stock actual en el almacén; se usa al generar la salida de mercancías por línea.
    /// </summary>
    public decimal StockActual
    {
        get => _stockActual;
        set { if (_stockActual != value) { _stockActual = value; OnPropertyChanged(); } }
    }

    public int? EmpleadoCode
    {
        get => _empleadoCode;
        set { if (_empleadoCode != value) { _empleadoCode = value; OnPropertyChanged(); } }
    }

    public string? EmpleadoNombre
    {
        get => _empleadoNombre;
        set { if (_empleadoNombre != value) { _empleadoNombre = value; OnPropertyChanged(); } }
    }

    public string EmpleadoDisplay =>
        EmpleadoCode.HasValue
            ? (string.IsNullOrWhiteSpace(EmpleadoNombre) ? EmpleadoCode.Value.ToString() : $"{EmpleadoCode.Value} - {EmpleadoNombre}")
            : "Sin empleado";

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}