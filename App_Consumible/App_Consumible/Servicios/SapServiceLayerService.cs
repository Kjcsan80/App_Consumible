using App_Consumible.Modelos;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace App_Consumible.Servicios
{
    public class SapServiceLayerService : IDisposable
    {
        private string _serviceLayerUrl;
        private string _companyDb;
        private string _userName;
        private string _password;
        private string _sessionId;
        private bool _allowInvalidCerts = true;
        private bool _disposed;

        private HttpClient _httpClient;

        public SapServiceLayerService()
        {
            CrearClienteHttp();
        }

        public SapServiceLayerService(string serviceLayerUrl, string companyDb, string userName, string password, bool allowInvalidCerts = true)
        {
            ConfigurarConexion(serviceLayerUrl, companyDb, userName, password, allowInvalidCerts);
        }

        /// <summary>
        /// Configura o actualiza los parámetros de conexión y la política de certificados.
        /// </summary>
        public void ConfigurarConexion(string serviceLayerUrl, string companyDb, string userName, string password, bool allowInvalidCerts = true)
        {
            _serviceLayerUrl = (serviceLayerUrl ?? string.Empty).Trim().TrimEnd('/');
            _companyDb = (companyDb ?? string.Empty).Trim();
            _userName = (userName ?? string.Empty).Trim();
            _password = password ?? string.Empty;
            _sessionId = null;

            if (_allowInvalidCerts != allowInvalidCerts || _httpClient == null)
            {
                _allowInvalidCerts = allowInvalidCerts;
                CrearClienteHttp();
            }
        }

        private void CrearClienteHttp()
        {
            _httpClient?.Dispose();

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            if (_allowInvalidCerts)
            {
                handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
            }

            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>
        /// Inicia sesión en SAP Service Layer y almacena el B1SESSION.
        /// </summary>
        public async Task<bool> LoginAsync()
        {
            if (string.IsNullOrWhiteSpace(_serviceLayerUrl))
                throw new Exception("La URL de Service Layer no está configurada.");

            string url = $"{_serviceLayerUrl}/b1s/v1/Login";

            var loginData = new
            {
                CompanyDB = _companyDb,
                UserName = _userName,
                Password = _password
            };

            string jsonBody = JsonConvert.SerializeObject(loginData);

            try
            {
                using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                using var response = await _httpClient.PostAsync(url, content);

                if (!response.IsSuccessStatusCode)
                {
                    string errorContent = await response.Content.ReadAsStringAsync();
                    throw new Exception($"Error de SAP al iniciar sesión: {errorContent}");
                }

                if (response.Headers.TryGetValues("Set-Cookie", out var cookieHeaders))
                {
                    foreach (var header in cookieHeaders)
                    {
                        var match = Regex.Match(header, @"B1SESSION=([^;]+)");
                        if (match.Success)
                        {
                            _sessionId = match.Groups[1].Value;
                            return true;
                        }
                    }
                }
            }
            catch (HttpRequestException httpEx)
            {
                throw new Exception($"Error de red en LoginAsync: {httpEx.Message}");
            }
            catch (TaskCanceledException)
            {
                throw new Exception("Tiempo de espera agotado al conectar con SAP Service Layer.");
            }
            catch (Exception ex) when (ex.Message.StartsWith("Error de SAP"))
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new Exception($"Excepción general en LoginAsync: {ex.Message}");
            }

            return false;
        }

        public async Task LogoutAsync()
        {
            if (string.IsNullOrEmpty(_sessionId) || string.IsNullOrWhiteSpace(_serviceLayerUrl))
                return;

            string url = $"{_serviceLayerUrl}/b1s/v1/Logout";

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.Add("Cookie", $"B1SESSION={_sessionId}");
                using var response = await _httpClient.SendAsync(request);
            }
            catch
            {
                // Ignorar errores al cerrar sesión
            }
            finally
            {
                _sessionId = null;
            }
        }

        private async Task<HttpResponseMessage> EnviarConSesionAsync(HttpMethod method, string url, string jsonBody = null)
        {
            if (string.IsNullOrEmpty(_sessionId))
            {
                await LoginAsync();
            }

            var response = await EnviarPeticionInternaAsync(method, url, jsonBody);

            // Reintentar una vez si la sesión expiró en SAP (401)
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                response.Dispose();
                _sessionId = null;
                await LoginAsync();
                response = await EnviarPeticionInternaAsync(method, url, jsonBody);
            }

            return response;
        }

        private async Task<HttpResponseMessage> EnviarPeticionInternaAsync(HttpMethod method, string url, string jsonBody)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            if (!string.IsNullOrEmpty(_sessionId))
            {
                request.Headers.Add("Cookie", $"B1SESSION={_sessionId}");
            }

            if (jsonBody != null)
            {
                request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            }

            return await _httpClient.SendAsync(request);
        }

        private static string EscaparOData(string valor) => (valor ?? string.Empty).Replace("'", "''");

        /// <summary>
        /// Obtiene los almacenes activos de SAP B1 para llenar los selectores.
        /// </summary>
        //public async Task<List<AlmacenSapModel>> ObtenerAlmacenesAsync()
        //{
        //    string url = $"{_serviceLayerUrl}/b1s/v1/Warehouses?$select=WarehouseCode,WarehouseName&$filter=Inactive eq 'tNO'";
        //    var responseJson = await EjecutarGetRequestAsync(url);

        //    var obj = JObject.Parse(responseJson);
        //    var lista = new List<AlmacenSapModel>();

        //    if (obj["value"] is JArray values)
        //    {
        //        foreach (var item in values)
        //        {
        //            lista.Add(new AlmacenSapModel
        //            {
        //                WhsCode = item["WarehouseCode"]?.ToString(),
        //                WhsName = item["WarehouseName"]?.ToString()
        //            });
        //        }
        //    }
        //    return lista;
        //}


        //public async Task<List<AlmacenSapModel>> ObtenerAlmacenesAsync(IEnumerable<string>? codigosPermitidos = null)
        //{
        //    string url = $"{_serviceLayerUrl}/b1s/v1/Warehouses?$select=WarehouseCode,WarehouseName";
        //    var responseJson = await EjecutarGetRequestAsync(url);

        //    var obj = JObject.Parse(responseJson);
        //    var lista = new List<AlmacenSapModel>();

        //    if (obj["value"] is JArray values)
        //    {
        //        foreach (var item in values)
        //        {
        //            lista.Add(new AlmacenSapModel
        //            {
        //                WhsCode = item["WarehouseCode"]?.ToString(),
        //                WhsName = item["WarehouseName"]?.ToString()
        //            });
        //        }
        //    }

        //    var permitidos = codigosPermitidos?
        //        .Where(c => !string.IsNullOrWhiteSpace(c))
        //        .Select(c => c.Trim())
        //        .ToHashSet(StringComparer.OrdinalIgnoreCase);

        //    if (permitidos is { Count: > 0 })
        //    {
        //        lista = lista
        //            .Where(a => !string.IsNullOrWhiteSpace(a.WhsCode) && permitidos.Contains(a.WhsCode.Trim()))
        //            .ToList();
        //    }

        //    return lista;
        //}


        public async Task<string?> ObtenerCuentaPredeterminadaAsync(string tabla = "APPCONS", string campo = "CUENTA")
        {
            if (string.IsNullOrWhiteSpace(_serviceLayerUrl))
                throw new InvalidOperationException("La URL de Service Layer (_serviceLayerUrl) no está configurada.");

            string baseUrl = _serviceLayerUrl.Trim().TrimEnd('/');
            if (!baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                baseUrl = $"https://{baseUrl}";
            }

            string tablaEscapada = tabla.Replace("'", "''");
            string campoEscapado = campo.Replace("'", "''");
            string filter = Uri.EscapeDataString($"U_Tabla eq '{tablaEscapada}' and U_campo eq '{campoEscapado}'");
            string url = $"{baseUrl}/b1s/v1/GG_PARAMETROS?$select=U_valor&$filter={filter}&$top=1";

            var responseJson = await EjecutarGetRequestAsync(url);
            if (string.IsNullOrWhiteSpace(responseJson))
                return null;

            var obj = JObject.Parse(responseJson);
            if (obj["value"] is JArray values && values.Count > 0)
            {
                return values[0]["U_valor"]?.ToString()?.Trim();
            }

            return null;
        }



        public async Task<List<AlmacenSapModel>> ObtenerAlmacenesAsync(IEnumerable<string>? codigosPermitidos = null)
        {
            if (string.IsNullOrWhiteSpace(_serviceLayerUrl))
                throw new InvalidOperationException("La URL de Service Layer (_serviceLayerUrl) no está configurada.");

            string baseUrl = _serviceLayerUrl.Trim().TrimEnd('/');
            if (!baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                baseUrl = $"https://{baseUrl}";
            }

            var permitidos = codigosPermitidos?
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .SelectMany(c => c.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            string? siguienteUrl = $"{baseUrl}/b1s/v1/Warehouses?$select=WarehouseCode,WarehouseName&$filter=Inactive eq 'tNO'";
            var lista = new List<AlmacenSapModel>();

            while (!string.IsNullOrWhiteSpace(siguienteUrl))
            {
                string urlAbsoluta = Uri.TryCreate(siguienteUrl, UriKind.Absolute, out var uriAbs)
                    ? uriAbs.ToString()
                    : $"{baseUrl}/b1s/v1/{siguienteUrl.TrimStart('/')}";

                var responseJson = await EjecutarGetRequestAsync(urlAbsoluta);
                if (string.IsNullOrWhiteSpace(responseJson))
                    break;

                var obj = JObject.Parse(responseJson);

                if (obj["value"] is JArray values)
                {
                    foreach (var item in values)
                    {
                        string? code = item["WarehouseCode"]?.ToString();
                        if (permitidos is { Count: > 0 } &&
                            (string.IsNullOrWhiteSpace(code) || !permitidos.Contains(code.Trim())))
                        {
                            continue;
                        }

                        lista.Add(new AlmacenSapModel
                        {
                            WhsCode = code,
                            WhsName = item["WarehouseName"]?.ToString()
                        });
                    }
                }

                siguienteUrl = obj["odata.nextLink"]?.ToString();
            }

            return lista;
        }


        public async Task<string?> ObtenerBodegaPredeterminadaAsync(string tabla = "APPCONS", string campo = "BODEGA")
        {
            if (string.IsNullOrWhiteSpace(_serviceLayerUrl))
                throw new InvalidOperationException("La URL de Service Layer (_serviceLayerUrl) no está configurada.");

            string baseUrl = _serviceLayerUrl.Trim().TrimEnd('/');
            if (!baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                baseUrl = $"https://{baseUrl}";
            }

            string filter = Uri.EscapeDataString($"U_Tabla eq '{tabla}' and U_campo eq '{campo}'");
            string url = $"{baseUrl}/b1s/v1/GG_PARAMETROS?$select=U_valor&$filter={filter}&$top=1";

            var responseJson = await EjecutarGetRequestAsync(url);
            if (string.IsNullOrWhiteSpace(responseJson))
                return null;

            var obj = JObject.Parse(responseJson);
            if (obj["value"] is JArray values && values.Count > 0)
            {
                return values[0]["U_valor"]?.ToString()?.Trim();
            }

            return null;
        }





        /// <summary>
        /// Busca un artículo por Código de Barras o ItemCode y calcula su stock disponible en el almacén de origen.
        /// </summary>
        public async Task<ArticuloTrasladoModel> ObtenerArticuloParaTrasladoAsync(string itemCodeOrBarCode, string fromWarehouse)
        {
            if (string.IsNullOrWhiteSpace(itemCodeOrBarCode)) return null;

            string safeCode = EscaparOData(itemCodeOrBarCode.Trim());
            string url = $"{_serviceLayerUrl}/b1s/v1/Items?$select=ItemCode,ItemName,ItemWarehouseInfoCollection&$filter=ItemCode eq '{safeCode}' or BarCode eq '{safeCode}'";

            string responseJson;
            try
            {
                responseJson = await EjecutarGetRequestAsync(url);
            }
            catch
            {
                return null;
            }

            var obj = JObject.Parse(responseJson);
            var values = obj["value"] as JArray;

            if (values == null || values.Count == 0) return null;

            var item = values[0];
            string itemCode = item["ItemCode"]?.ToString();
            string itemName = item["ItemName"]?.ToString();
            string uom = "Unidad";

            decimal stockEnAlmacen = 0;
            if (item["ItemWarehouseInfoCollection"] is JArray whsInfos)
            {
                var whsInfo = whsInfos.FirstOrDefault(w => w["WarehouseCode"]?.ToString() == fromWarehouse);
                if (whsInfo != null)
                {
                    decimal inStock = whsInfo["InStock"]?.Value<decimal>() ?? 0;
                    decimal committed = whsInfo["Committed"]?.Value<decimal>() ?? 0;
                    stockEnAlmacen = inStock - committed;
                }
            }

            return new ArticuloTrasladoModel
            {
                ItemCode = itemCode,
                ItemName = itemName,
                DeAlmacen = fromWarehouse,
                CantidadEnAlmacen = stockEnAlmacen,
                UnidadMedida = uom,
                Cantidad = 1
            };
        }



        public Task<(bool Exito, int DocEntry, int DocNum, string Error)> CrearSolicitudTrasladoAsync(
     string fromWhs, string toWhs, string comentarios, List<DetalleTrasladoModel> lineas)
        {
            return CrearSolicitudTrasladoAsync(fromWhs, toWhs, comentarios, null, null, lineas);
        }

        public async Task<(bool Exito, int DocEntry, int DocNum, string Error)> CrearSolicitudTrasladoAsync(
            string fromWhs,
            string toWhs,
            string comentarios,
            int? salesEmployeeCode,
            int? series,
            List<DetalleTrasladoModel> lineas)
        {
            string url = $"{_serviceLayerUrl}/b1s/v1/StockTransfers";

            string? empleadoStr = salesEmployeeCode.HasValue
                ? salesEmployeeCode.Value.ToString()
                : null;

            var stockTransferLines = lineas.Select(l =>
            {
                var linea = new Dictionary<string, object?>
                {
                    ["ItemCode"] = l.ItemCode,
                    ["Quantity"] = l.Cantidad,
                    ["WarehouseCode"] = toWhs,
                    ["FromWarehouseCode"] = fromWhs
                };

                if (!string.IsNullOrWhiteSpace(empleadoStr))
                {
                    linea["U_Empleado"] = empleadoStr;
                }

                return linea;
            }).ToList();

            var payload = new Dictionary<string, object?>
            {
                ["DocDate"] = DateTime.Now.ToString("yyyy-MM-dd"),
                ["TaxDate"] = DateTime.Now.ToString("yyyy-MM-dd"),
                ["FromWarehouse"] = fromWhs,
                ["ToWarehouse"] = toWhs,
                ["Comments"] = comentarios ?? string.Empty,
                ["U_DOC_DECLARABLE"] = "N",
                ["StockTransferLines"] = stockTransferLines
            };

            if (series.HasValue)
            {
                payload["Series"] = series.Value;
            }

            string jsonBody = JsonConvert.SerializeObject(payload);

            try
            {
                using var response = await EnviarConSesionAsync(HttpMethod.Post, url, jsonBody);
                string responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    try
                    {
                        var errObj = JObject.Parse(responseString);
                        string errMsg = errObj["error"]?["message"]?["value"]?.ToString() ?? responseString;
                        return (false, 0, 0, errMsg);
                    }
                    catch
                    {
                        return (false, 0, 0, responseString);
                    }
                }

                var resObj = JObject.Parse(responseString);
                int docEntry = resObj["DocEntry"]?.Value<int>() ?? 0;
                int docNum = resObj["DocNum"]?.Value<int>() ?? 0;
                return (true, docEntry, docNum, string.Empty);
            }
            catch (Exception ex)
            {
                return (false, 0, 0, ex.Message);
            }
        }










        /// <summary>
        /// Crea una Solicitud de Traslado de Stock (InventoryTransferRequests / OWQT) en SAP Business One.
        /// </summary>
        //public async Task<(bool Exito, int DocEntry, int DocNum, string Error)> CrearSolicitudTrasladoAsync(
        //    string fromWhs, string toWhs, string comentarios, List<DetalleTrasladoModel> lineas)
        //{
        //    string url = $"{_serviceLayerUrl}/b1s/v1/InventoryTransferRequests";

        //    var payload = new
        //    {
        //        DocDate = DateTime.Now.ToString("yyyy-MM-dd"),
        //        TaxDate = DateTime.Now.ToString("yyyy-MM-dd"),
        //        FromWarehouse = fromWhs,
        //        ToWarehouse = toWhs,
        //        Comments = comentarios,
        //        StockTransferLines = lineas.Select(l => new
        //        {
        //            ItemCode = l.ItemCode,
        //            Quantity = l.Cantidad,
        //            WarehouseCode = toWhs,
        //            FromWarehouseCode = fromWhs
        //        }).ToList()
        //    };

        //    string jsonBody = JsonConvert.SerializeObject(payload);

        //    try
        //    {
        //        using var response = await EnviarConSesionAsync(HttpMethod.Post, url, jsonBody);
        //        string responseString = await response.Content.ReadAsStringAsync();

        //        if (!response.IsSuccessStatusCode)
        //        {
        //            try
        //            {
        //                var errObj = JObject.Parse(responseString);
        //                string errMsg = errObj["error"]?["message"]?["value"]?.ToString() ?? responseString;
        //                return (false, 0, 0, errMsg);
        //            }
        //            catch
        //            {
        //                return (false, 0, 0, responseString);
        //            }
        //        }

        //        var resObj = JObject.Parse(responseString);
        //        int docEntry = resObj["DocEntry"]?.Value<int>() ?? 0;
        //        int docNum = resObj["DocNum"]?.Value<int>() ?? 0;
        //        return (true, docEntry, docNum, string.Empty);
        //    }
        //    catch (Exception ex)
        //    {
        //        return (false, 0, 0, ex.Message);
        //    }
        //}

        //private async Task<string> EjecutarGetRequestAsync(string url)
        //{
        //    using var response = await EnviarConSesionAsync(HttpMethod.Get, url);
        //    response.EnsureSuccessStatusCode();
        //    return await response.Content.ReadAsStringAsync();
        //}

        private async Task<string> EjecutarGetRequestAsync(string url)
        {
            using var response = await EnviarConSesionAsync(HttpMethod.Get, url);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                try
                {
                    var errObj = JObject.Parse(body);
                    string sapMsg = errObj["error"]?["message"]?["value"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(sapMsg))
                        throw new HttpRequestException($"SAP ({(int)response.StatusCode}): {sapMsg}");
                }
                catch (JsonReaderException)
                {
                    // Si no es JSON, lanzar con el texto recibido
                }

                throw new HttpRequestException($"HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {body}");
            }

            return body;
        }

        /// <summary>
        /// Obtiene las Solicitudes de Traslado abiertas (InventoryTransferRequests) filtradas por DocNum o comentario
        /// e incluye el stock real disponible del almacén de origen para cada línea.
        /// </summary>
        public async Task<List<SolicitudTrasladoHeaderModel>> ObtenerSolicitudesAbiertasAsync(string filtroDocNum = "")
        {
            string url = $"{_serviceLayerUrl}/b1s/v1/InventoryTransferRequests?$select=DocEntry,DocNum,DocDate,FromWarehouse,ToWarehouse,Comments,DocumentStatus,StockTransferLines&$filter=DocumentStatus eq 'bost_Open'";

            if (!string.IsNullOrWhiteSpace(filtroDocNum))
            {
                string limpio = filtroDocNum.Trim();
                if (int.TryParse(limpio, out int docNumInt))
                {
                    url += $" and DocNum eq {docNumInt}";
                }
                else
                {
                    string safeFiltro = EscaparOData(limpio);
                    url += $" and contains(Comments, '{safeFiltro}')";
                }
            }

            string responseJson = await EjecutarGetRequestAsync(url);
            var obj = JObject.Parse(responseJson);
            var lista = new List<SolicitudTrasladoHeaderModel>();

            var stockCache = new Dictionary<string, decimal>();
            var valuesArray = obj["value"] as JArray;
            if (valuesArray == null) return lista;

            foreach (var item in valuesArray)
            {
                string headerFromWhs = item["FromWarehouse"]?.ToString();
                var lineasModel = new List<DetalleTrasladoExistenteModel>();
                var lines = item["StockTransferLines"] as JArray;

                if (lines != null)
                {
                    foreach (var l in lines)
                    {
                        string itemCode = l["ItemCode"]?.ToString();
                        string lineFromWhs = l["FromWarehouseCode"]?.ToString();
                        string almacenOrigenEfectivo = !string.IsNullOrEmpty(lineFromWhs) ? lineFromWhs : headerFromWhs;

                        decimal stockActual = 0;
                        string cacheKey = $"{itemCode}_{almacenOrigenEfectivo}";

                        if (stockCache.TryGetValue(cacheKey, out decimal cachedStock))
                        {
                            stockActual = cachedStock;
                        }
                        else
                        {
                            var infoArt = await ObtenerArticuloParaTrasladoAsync(itemCode, almacenOrigenEfectivo);
                            stockActual = infoArt?.CantidadEnAlmacen ?? 0;
                            stockCache[cacheKey] = stockActual;
                        }

                        lineasModel.Add(new DetalleTrasladoExistenteModel
                        {
                            LineNum = l["LineNum"]?.Value<int>() ?? 0,
                            ItemCode = itemCode,
                            ItemDescription = l["ItemDescription"]?.ToString(),
                            Quantity = l["Quantity"]?.Value<decimal>() ?? 0,
                            StockEnAlmacenOrigen = stockActual,
                            WarehouseCode = l["WarehouseCode"]?.ToString(),
                            FromWarehouseCode = almacenOrigenEfectivo
                        });
                    }
                }

                lista.Add(new SolicitudTrasladoHeaderModel
                {
                    DocEntry = item["DocEntry"]?.Value<int>() ?? 0,
                    DocNum = item["DocNum"]?.Value<int>() ?? 0,
                    DocDate = item["DocDate"]?.ToString(),
                    FromWarehouse = headerFromWhs,
                    ToWarehouse = item["ToWarehouse"]?.ToString(),
                    Comments = item["Comments"]?.ToString(),
                    Lines = lineasModel
                });
            }

            return lista;
        }

        /// <summary>
        /// Actualiza (PATCH) una Solicitud de Traslado abierta existente en SAP B1.
        /// </summary>
        public async Task<(bool Exito, string Error)> ActualizarSolicitudTrasladoAsync(
            int docEntry, string comentarios, List<DetalleTrasladoExistenteModel> lineas)
        {
            string url = $"{_serviceLayerUrl}/b1s/v1/InventoryTransferRequests({docEntry})";

            var payload = new
            {
                Comments = comentarios,
                StockTransferLines = lineas.Select(l => new
                {
                    LineNum = l.LineNum,
                    ItemCode = l.ItemCode,
                    Quantity = l.CantidadModificada,
                    WarehouseCode = l.WarehouseCode,
                    FromWarehouseCode = l.FromWarehouseCode
                }).ToList()
            };

            string jsonBody = JsonConvert.SerializeObject(payload);

            try
            {
                using var response = await EnviarConSesionAsync(HttpMethod.Patch, url, jsonBody);
                if (!response.IsSuccessStatusCode)
                {
                    string errorContent = await response.Content.ReadAsStringAsync();
                    try
                    {
                        var errObj = JObject.Parse(errorContent);
                        string errMsg = errObj["error"]?["message"]?["value"]?.ToString() ?? errorContent;
                        return (false, errMsg);
                    }
                    catch
                    {
                        return (false, errorContent);
                    }
                }

                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }


        public async Task<(bool Exito, int DocEntry, int DocNum, string Error)> CrearSalidaMercanciasAsync(
        string warehouseCode,
        string comentarios,
        int? salesEmployeeCode,
        string? cuentaContable,
        List<DetalleTrasladoModel> lineas)
        {
            string url = $"{_serviceLayerUrl}/b1s/v1/InventoryGenExits";

            string? cuentaLimpia = string.IsNullOrWhiteSpace(cuentaContable)
                ? null
                : cuentaContable.Trim();

            var documentLines = lineas.Select(l =>
            {
                var linea = new Dictionary<string, object>
                {
                    ["ItemCode"] = l.ItemCode,
                    ["Quantity"] = l.Cantidad,
                    ["WarehouseCode"] = warehouseCode
                };

                //if (!string.IsNullOrWhiteSpace(cuentaLimpia))
                //{
                //    linea["AccountCode"] = cuentaLimpia;
                //}

                if (salesEmployeeCode.HasValue)
                {
                    linea["U_Empleado"] = salesEmployeeCode.Value;
                }

                return linea;
            }).ToList();

            var payload = new Dictionary<string, object?>
            {
                ["DocDate"] = DateTime.Now.ToString("yyyy-MM-dd"),
                ["TaxDate"] = DateTime.Now.ToString("yyyy-MM-dd"),
                ["Comments"] = comentarios,
                ["DocumentLines"] = documentLines
            };

            string jsonBody = JsonConvert.SerializeObject(payload);

            try
            {
                using var response = await EnviarConSesionAsync(HttpMethod.Post, url, jsonBody);
                string responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    try
                    {
                        var errObj = JObject.Parse(responseString);
                        string errMsg = errObj["error"]?["message"]?["value"]?.ToString() ?? responseString;
                        return (false, 0, 0, errMsg);
                    }
                    catch
                    {
                        return (false, 0, 0, responseString);
                    }
                }

                var resObj = JObject.Parse(responseString);
                int docEntry = resObj["DocEntry"]?.Value<int>() ?? 0;
                int docNum = resObj["DocNum"]?.Value<int>() ?? 0;
                return (true, docEntry, docNum, string.Empty);
            }
            catch (Exception ex)
            {
                return (false, 0, 0, ex.Message);
            }
        }


        //    public async Task<(bool Exito, int DocEntry, int DocNum, string Error)> CrearSalidaMercanciasAsync(
        //string warehouseCode,
        //string comentarios,
        //int? salesEmployeeCode,
        //string? cuentaContable,
        //List<DetalleTrasladoModel> lineas)
        //    {
        //        string url = $"{_serviceLayerUrl}/b1s/v1/InventoryGenExits";

        //        string? cuentaLimpia = string.IsNullOrWhiteSpace(cuentaContable)
        //            ? null
        //            : cuentaContable.Trim();

        //        var documentLines = lineas.Select(l =>
        //        {
        //            var linea = new Dictionary<string, object>
        //            {
        //                ["ItemCode"] = l.ItemCode,
        //                ["Quantity"] = l.Cantidad,
        //                ["WarehouseCode"] = warehouseCode
        //            };

        //            if (!string.IsNullOrWhiteSpace(cuentaLimpia))
        //            {
        //                linea["AccountCode"] = cuentaLimpia;
        //            }

        //            return linea;
        //        }).ToList();

        //        var payload = new Dictionary<string, object?>
        //        {
        //            ["DocDate"] = DateTime.Now.ToString("yyyy-MM-dd"),
        //            ["TaxDate"] = DateTime.Now.ToString("yyyy-MM-dd"),
        //            ["Comments"] = comentarios,
        //            ["DocumentLines"] = documentLines
        //        };

        //        if (salesEmployeeCode.HasValue)
        //        {
        //            payload["U_Empleado"] = salesEmployeeCode.Value;
        //        }

        //        string jsonBody = JsonConvert.SerializeObject(payload);

        //        try
        //        {
        //            using var response = await EnviarConSesionAsync(HttpMethod.Post, url, jsonBody);
        //            string responseString = await response.Content.ReadAsStringAsync();

        //            if (!response.IsSuccessStatusCode)
        //            {
        //                try
        //                {
        //                    var errObj = JObject.Parse(responseString);
        //                    string errMsg = errObj["error"]?["message"]?["value"]?.ToString() ?? responseString;
        //                    return (false, 0, 0, errMsg);
        //                }
        //                catch
        //                {
        //                    return (false, 0, 0, responseString);
        //                }
        //            }

        //            var resObj = JObject.Parse(responseString);
        //            int docEntry = resObj["DocEntry"]?.Value<int>() ?? 0;
        //            int docNum = resObj["DocNum"]?.Value<int>() ?? 0;
        //            return (true, docEntry, docNum, string.Empty);
        //        }
        //        catch (Exception ex)
        //        {
        //            return (false, 0, 0, ex.Message);
        //        }
        //    }



        //    public async Task<(bool Exito, int DocEntry, int DocNum, string Error)> CrearSalidaMercanciasAsync(
        //string warehouseCode,
        //string comentarios,
        //int? salesEmployeeCode,
        //string? cuentaContable,
        //List<DetalleTrasladoModel> lineas)
        //    {
        //        string url = $"{_serviceLayerUrl}/b1s/v1/InventoryGenExits";

        //        var payload = new
        //        {
        //            DocDate = DateTime.Now.ToString("yyyy-MM-dd"),
        //            TaxDate = DateTime.Now.ToString("yyyy-MM-dd"),
        //            Comments = comentarios,
        //            U_Empleado = salesEmployeeCode,
        //            DocumentLines = lineas.Select(l => new
        //            {
        //                ItemCode = l.ItemCode,
        //                Quantity = l.Cantidad,
        //                WarehouseCode = warehouseCode,
        //                AccountCode = string.IsNullOrWhiteSpace(cuentaContable) ? null : cuentaContable.Trim()
        //            }).ToList()
        //        };

        //        string jsonBody = JsonConvert.SerializeObject(payload);

        //        try
        //        {
        //            using var response = await EnviarConSesionAsync(HttpMethod.Post, url, jsonBody);
        //            string responseString = await response.Content.ReadAsStringAsync();

        //            if (!response.IsSuccessStatusCode)
        //            {
        //                try
        //                {
        //                    var errObj = JObject.Parse(responseString);
        //                    string errMsg = errObj["error"]?["message"]?["value"]?.ToString() ?? responseString;
        //                    return (false, 0, 0, errMsg);
        //                }
        //                catch
        //                {
        //                    return (false, 0, 0, responseString);
        //                }
        //            }

        //            var resObj = JObject.Parse(responseString);
        //            int docEntry = resObj["DocEntry"]?.Value<int>() ?? 0;
        //            int docNum = resObj["DocNum"]?.Value<int>() ?? 0;
        //            return (true, docEntry, docNum, string.Empty);
        //        }
        //        catch (Exception ex)
        //        {
        //            return (false, 0, 0, ex.Message);
        //        }
        //    }



        //public async Task<List<EmpleadoVentaSapModel>> ObtenerEmpleadosVentaAsync()
        //{
        //    string url = $"{_serviceLayerUrl}/b1s/v1/SalesPersons?$select=SalesEmployeeCode,SalesEmployeeName&$filter=Active eq 'tYES'";
        //    var responseJson = await EjecutarGetRequestAsync(url);
        //    var obj = JObject.Parse(responseJson);
        //    var lista = new List<EmpleadoVentaSapModel>();

        //    if (obj["value"] is JArray values)
        //    {
        //        foreach (var item in values)
        //        {
        //            lista.Add(new EmpleadoVentaSapModel
        //            {
        //                SalesEmployeeCode = item["SalesEmployeeCode"]?.Value<int>() ?? 0,
        //                SalesEmployeeName = item["SalesEmployeeName"]?.ToString()
        //            });
        //        }
        //    }

        //    return lista;
        //}


        public async Task<List<EmpleadoVentaSapModel>> ObtenerEmpleadosVentaAsync()
        {
            if (string.IsNullOrWhiteSpace(_serviceLayerUrl))
                throw new InvalidOperationException("La URL de Service Layer (_serviceLayerUrl) no está configurada.");

            string baseUrl = _serviceLayerUrl.Trim().TrimEnd('/');
            if (!baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                baseUrl = $"https://{baseUrl}";
            }

            //string filtroOData = Uri.EscapeDataString("Active eq 'tYES'  and GovernmentID ne null ");
            //  string? siguienteUrl = $"{baseUrl}/b1s/v1/EmployeesInfo?$select=EmployeeID,FirstName,MiddleName,LastName,GovID&$filter={filtroOData}";

            string filtroOData = Uri.EscapeDataString("Active eq 'tYES' and IdNumber ne null");
            string? siguienteUrl = $"{baseUrl}/b1s/v1/EmployeesInfo?$select=EmployeeID,FirstName,MiddleName,LastName,IdNumber&$filter={filtroOData}";

            var lista = new List<EmpleadoVentaSapModel>();

            while (!string.IsNullOrWhiteSpace(siguienteUrl))
            {
                string urlAbsoluta = Uri.TryCreate(siguienteUrl, UriKind.Absolute, out var uriAbs)
                    ? uriAbs.ToString()
                    : $"{baseUrl}/b1s/v1/{siguienteUrl.TrimStart('/')}";

                var responseJson = await EjecutarGetRequestAsync(urlAbsoluta);
                if (string.IsNullOrWhiteSpace(responseJson))
                    break;

                var obj = JObject.Parse(responseJson);

                if (obj["value"] is JArray values)
                {
                    foreach (var item in values)
                    {
                        string govId = item["IdNumber"]?.ToString()?.Trim() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(govId))
                            continue;

                        string nombre = item["FirstName"]?.ToString()?.Trim() ?? string.Empty;
                        string segundoNombre = item["MiddleName"]?.ToString()?.Trim() ?? string.Empty;
                        string apellido = item["LastName"]?.ToString()?.Trim() ?? string.Empty;

                        string nombreCompleto = string.Join(" ",
                            new[] { nombre, segundoNombre, apellido }.Where(p => !string.IsNullOrWhiteSpace(p)));

                        lista.Add(new EmpleadoVentaSapModel
                        {
                            SalesEmployeeCode = item["EmployeeID"]?.Value<int>() ?? 0,
                            SalesEmployeeName = nombreCompleto,
                            GovID = govId
                        });
                    }
                }

                siguienteUrl = obj["odata.nextLink"]?.ToString();
            }

            return lista;
        }


        public async Task<(bool Exito, int DocEntry, int DocNum, string Error)> CrearSolicitudTrasladoAsync(
            string fromWhs, string toWhs, string comentarios, int? salesPersonCode, List<DetalleTrasladoModel> lineas)
        {
            string url = $"{_serviceLayerUrl}/b1s/v1/InventoryTransferRequests";

            var payload = new
            {
                DocDate = DateTime.Now.ToString("yyyy-MM-dd"),
                TaxDate = DateTime.Now.ToString("yyyy-MM-dd"),
                FromWarehouse = fromWhs,
                ToWarehouse = toWhs,
                Comments = comentarios,
                SalesPersonCode = salesPersonCode,
                StockTransferLines = lineas.Select(l => new
                {
                    ItemCode = l.ItemCode,
                    Quantity = l.Cantidad,
                    WarehouseCode = toWhs,
                    FromWarehouseCode = fromWhs
                }).ToList()
            };

            string jsonBody = JsonConvert.SerializeObject(payload);

            try
            {
                using var response = await EnviarConSesionAsync(HttpMethod.Post, url, jsonBody);
                string responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    try
                    {
                        var errObj = JObject.Parse(responseString);
                        string errMsg = errObj["error"]?["message"]?["value"]?.ToString() ?? responseString;
                        return (false, 0, 0, errMsg);
                    }
                    catch
                    {
                        return (false, 0, 0, responseString);
                    }
                }

                var resObj = JObject.Parse(responseString);
                int docEntry = resObj["DocEntry"]?.Value<int>() ?? 0;
                int docNum = resObj["DocNum"]?.Value<int>() ?? 0;
                return (true, docEntry, docNum, string.Empty);
            }
            catch (Exception ex)
            {
                return (false, 0, 0, ex.Message);
            }
        }

        public async Task<List<BajaTrasladoLineaModel>> ObtenerLineasTransferenciaPorSeriesAsync(string[] series)
        {
            var resultado = new List<BajaTrasladoLineaModel>();
            if (series == null || series.Length == 0)
                return resultado;

            var seriesBuscadas = new HashSet<string>(
                series.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);

            if (seriesBuscadas.Count == 0)
                return resultado;

            string selectCampos = "DocEntry,DocNum,Series,ToWarehouse,SalesPersonCode,StockTransferLines";
            string url = $"{_serviceLayerUrl}/b1s/v1/StockTransfers?$select={Uri.EscapeDataString(selectCampos)}&$orderby=DocEntry desc&$top=100";

            using var response = await EnviarConSesionAsync(HttpMethod.Get, url, null);
            string json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new Exception($"Error al consultar transferencias en Service Layer: {json}");

            var doc = JObject.Parse(json);
            var traslados = doc["value"] as JArray;
            if (traslados == null || traslados.Count == 0)
                return resultado;

            var cacheStock = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

            foreach (var traslado in traslados)
            {
                string? serieRaw = traslado["Series"]?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(serieRaw) || !seriesBuscadas.Contains(serieRaw))
                    continue;

                int docEntry = traslado["DocEntry"]?.Value<int?>() ?? 0;
                int docNum = traslado["DocNum"]?.Value<int?>() ?? 0;
                int? serieInt = int.TryParse(serieRaw, out int sNum) ? sNum : null;
                string? whsCabecera = traslado["ToWarehouse"]?.Value<string>();

                int? salesPerson = traslado["SalesPersonCode"]?.Value<int?>();
                int? empCabecera = (salesPerson.HasValue && salesPerson.Value > 0) ? salesPerson.Value : null;

                var lineas = traslado["StockTransferLines"] as JArray;
                if (lineas == null) continue;

                foreach (var l in lineas)
                {
                    string itemCode = l["ItemCode"]?.Value<string>()?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(itemCode)) continue;

                    string itemName = l["ItemDescription"]?.Value<string>() ?? itemCode;
                    decimal cantTraslado = l["Quantity"]?.Value<decimal?>() ?? 0m;
                    string whsLinea = l["WarehouseCode"]?.Value<string>()?.Trim()
                                   ?? whsCabecera?.Trim()
                                   ?? string.Empty;

                    int? empUdfLinea = l["U_Empleado"]?.Value<int?>();
                    int? empLinea = (empUdfLinea.HasValue && empUdfLinea.Value > 0) ? empUdfLinea.Value : empCabecera;

                    decimal stockActual = 0m;
                    if (!string.IsNullOrWhiteSpace(whsLinea))
                    {
                        string clave = $"{itemCode}|{whsLinea}";
                        if (!cacheStock.TryGetValue(clave, out stockActual))
                        {
                            var art = await ObtenerArticuloParaTrasladoAsync(itemCode, whsLinea);
                            stockActual = art?.CantidadEnAlmacen ?? 0m;
                            cacheStock[clave] = stockActual;
                        }
                    }

                    // Solo incluir ítems con stock actual mayor a cero
                    if (stockActual <= 0m)
                        continue;

                    resultado.Add(new BajaTrasladoLineaModel
                    {
                        DocEntryTraslado = docEntry,
                        DocNumTraslado = docNum,
                        SerieTraslado = serieInt,
                        WarehouseCode = whsLinea,
                        ItemCode = itemCode,
                        ItemName = itemName,
                        CantidadTransferencia = cantTraslado,
                        StockActual = stockActual,
                        EmpleadoCode = empLinea
                    });
                }
            }

            return resultado;
        }


        public async Task<(bool Exito, string Error)> MarcarTransferenciaSalidaMercanciaAsync(int docEntry, string valor = "S")
        {
            if (docEntry <= 0)
                return (false, "DocEntry de transferencia inválido.");

            string url = $"{_serviceLayerUrl}/b1s/v1/StockTransfers({docEntry})";
            var payload = new JObject
            {
                ["U_SalidaMerca"] = valor
            };

            using var response = await EnviarConSesionAsync(new HttpMethod("PATCH"), url, payload.ToString());
            string content = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                return (false, $"Error al actualizar U_SalidaMerca en transferencia {docEntry}: {content}");

            return (true, string.Empty);
        }


        //public async Task<List<BajaTrasladoLineaModel>> ObtenerLineasTransferenciaPorSeriesAsync(string[] series)
        //{
        //    var resultado = new List<BajaTrasladoLineaModel>();
        //    if (series == null || series.Length == 0)
        //        return resultado;

        //    var seriesValidas = series
        //        .Where(s => int.TryParse(s.Trim(), out _))
        //        .Select(s => int.Parse(s.Trim()))
        //        .Distinct()
        //        .ToList();

        //    if (seriesValidas.Count == 0)
        //        return resultado;

        //    string filtroSeries = string.Join(" or ", seriesValidas.Select(id => $"Series eq {id}"));
        //    string url = $"{_serviceLayerUrl}/b1s/v1/StockTransfers?$filter={Uri.EscapeDataString(filtroSeries)}";

        //    using var response = await EnviarConSesionAsync(HttpMethod.Get, url, null);
        //    string json = await response.Content.ReadAsStringAsync();

        //    if (!response.IsSuccessStatusCode)
        //        throw new Exception($"Error al consultar transferencias en Service Layer: {json}");

        //    var doc = JObject.Parse(json);
        //    var traslados = doc["value"] as JArray;
        //    if (traslados == null || traslados.Count == 0)
        //        return resultado;

        //    // Cacheamos stock consultado por (ItemCode|WarehouseCode) para no repetir llamadas
        //    var cacheStock = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        //    foreach (var traslado in traslados)
        //    {
        //        int docEntry = traslado["DocEntry"]?.Value<int?>() ?? 0;
        //        int docNum = traslado["DocNum"]?.Value<int?>() ?? 0;
        //        int? serie = traslado["Series"]?.Value<int?>();
        //        string? whsCabecera = traslado["ToWarehouse"]?.Value<string>();
        //        int? empCabecera = traslado["SalesPersonCode"]?.Value<int?>()
        //                        ?? traslado["U_Empleado"]?.Value<int?>();

        //        var lineas = traslado["StockTransferLines"] as JArray;
        //        if (lineas == null) continue;

        //        foreach (var l in lineas)
        //        {
        //            string itemCode = l["ItemCode"]?.Value<string>()?.Trim() ?? string.Empty;
        //            if (string.IsNullOrWhiteSpace(itemCode)) continue;

        //            string itemName = l["ItemDescription"]?.Value<string>() ?? itemCode;
        //            decimal cantTraslado = l["Quantity"]?.Value<decimal?>() ?? 0m;
        //            string whsLinea = l["WarehouseCode"]?.Value<string>()?.Trim()
        //                           ?? whsCabecera?.Trim()
        //                           ?? string.Empty;
        //            int? empLinea = l["U_Empleado"]?.Value<int?>() ?? empCabecera;

        //            decimal stockActual = 0m;
        //            if (!string.IsNullOrWhiteSpace(whsLinea))
        //            {
        //                string clave = $"{itemCode}|{whsLinea}";
        //                if (!cacheStock.TryGetValue(clave, out stockActual))
        //                {
        //                    var art = await ObtenerArticuloParaTrasladoAsync(itemCode, whsLinea);
        //                    stockActual = art?.CantidadEnAlmacen ?? 0m;
        //                    cacheStock[clave] = stockActual;
        //                }
        //            }

        //            resultado.Add(new BajaTrasladoLineaModel
        //            {
        //                DocEntryTraslado = docEntry,
        //                DocNumTraslado = docNum,
        //                SerieTraslado = serie,
        //                WarehouseCode = whsLinea,
        //                ItemCode = itemCode,
        //                ItemName = itemName,
        //                CantidadTransferencia = cantTraslado,
        //                StockActual = stockActual,
        //                EmpleadoCode = empLinea
        //            });
        //        }
        //    }

        //    return resultado;
        //}


        public void Dispose()
        {
            if (!_disposed)
            {
                _httpClient?.Dispose();
                _disposed = true;
            }
        }
    }
}
