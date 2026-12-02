using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Maui.Storage;

namespace App_Consumible.Servicios;

public class SapConfigModel
{
    public string ServiceLayerUrl { get; set; } = "https://192.168.1.27:50000";
    public bool AllowInvalidCerts { get; set; } = true;
    public List<string> Databases { get; set; } = new();
}

public class SapConfigService
{
    private const string ConfigFileName = "sapconfig.json";
    private SapConfigModel _cachedConfig;

    public async Task<SapConfigModel> ObtenerConfiguracionAsync()
    {
        if (_cachedConfig != null)
            return _cachedConfig;

        await using var stream = await FileSystem.OpenAppPackageFileAsync(ConfigFileName);
        using var reader = new StreamReader(stream);
        string json = await reader.ReadToEndAsync();

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        _cachedConfig = JsonSerializer.Deserialize<SapConfigModel>(json, options)
                        ?? throw new Exception("El archivo sapconfig.json está vacío o mal formado.");

        return _cachedConfig;
    }
}