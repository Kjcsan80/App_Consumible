using App_Consumible.Servicios;
using App_Consumible.ViewModels;
using App_Consumible.Vistas;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ZXing.Net.Maui.Controls;

namespace App_Consumible
{
    public static class MauiProgramExtensions
    {
        public static MauiAppBuilder UseSharedMauiApp(this MauiAppBuilder builder)
        {
            builder
                .UseMauiApp<App>()
                .UseBarcodeReader()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // Servicios compartidos durante la sesión activa
            builder.Services.AddSingleton<SapConfigService>();
            builder.Services.AddSingleton<SapServiceLayerService>();

            // Pantalla y ViewModel de Login
            builder.Services.AddTransient<LoginViewModel>();
            builder.Services.AddTransient<LoginPage>();

            // Pantalla y ViewModel del Menú Principal (selección de operación)
            builder.Services.AddTransient<MenuPrincipalViewModel>();
            builder.Services.AddTransient<MenuPrincipalPage>();

            // Pantalla y ViewModel de Salida de Mercancías
            builder.Services.AddTransient<SalidaMercaciasViewModel>();
            builder.Services.AddTransient<SalidaMercaciasPage>();

            // Pantalla y ViewModel de Solicitud de Traslado
            builder.Services.AddTransient<SolicitudTrasladoViewModel>();
            builder.Services.AddTransient<SolicitudTrasladoPage>();

            // Pantalla y ViewModel de Baja por Transferencia
            builder.Services.AddTransient<BajaTrasladosViewModel>();
            builder.Services.AddTransient<BajaTrasladosPage>();

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder;
        }
    }
}