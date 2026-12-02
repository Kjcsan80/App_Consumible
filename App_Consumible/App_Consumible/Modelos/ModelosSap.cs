using System.Collections.Generic;

namespace App_Consumible.Modelos
{
    public class AlmacenSapModel
    {
        public string WhsCode { get; set; }
        public string WhsName { get; set; }
        public string Display => $"{WhsCode} - {WhsName}";
    }

    public class EmpleadoVentaSapModel
    {
        public int SalesEmployeeCode { get; set; }
        public string SalesEmployeeName { get; set; }
        public string GovID { get; set; }
        public string Display => string.IsNullOrWhiteSpace(GovID)
            ? $"{SalesEmployeeCode} - {SalesEmployeeName}"
            : $"{GovID} - {SalesEmployeeName}";
    }

    public class ArticuloTrasladoModel
    {
        public string ItemCode { get; set; }
        public string ItemName { get; set; }
        public string DeAlmacen { get; set; }
        public decimal CantidadEnAlmacen { get; set; }
        public string UnidadMedida { get; set; }
        public decimal Cantidad { get; set; }
    }

    public class DetalleTrasladoModel
    {
        public string ItemCode { get; set; }
        public string ItemName { get; set; }
        public decimal StockDisponible { get; set; }
        public decimal Cantidad { get; set; }
    }

    public class SolicitudTrasladoHeaderModel
    {
        public int DocEntry { get; set; }
        public int DocNum { get; set; }
        public string DocDate { get; set; }
        public string FromWarehouse { get; set; }
        public string ToWarehouse { get; set; }
        public string Comments { get; set; }
        public List<DetalleTrasladoExistenteModel> Lines { get; set; }
    }

    public class DetalleTrasladoExistenteModel
    {
        public int LineNum { get; set; }
        public string ItemCode { get; set; }
        public string ItemDescription { get; set; }
        public decimal Quantity { get; set; }
        public decimal StockEnAlmacenOrigen { get; set; }
        public decimal CantidadModificada { get; set; }
        public string WarehouseCode { get; set; }
        public string FromWarehouseCode { get; set; }
    }
}