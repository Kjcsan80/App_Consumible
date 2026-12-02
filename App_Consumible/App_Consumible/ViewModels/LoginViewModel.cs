using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using App_Consumible.Servicios;
using App_Consumible.Vistas;

namespace App_Consumible.ViewModels
{
    public class LoginViewModel : INotifyPropertyChanged
    {
        private readonly SapServiceLayerService _sapService;
        private readonly SapConfigService _configService;
        private readonly IServiceProvider _serviceProvider;

        private string _serviceLayerUrl;
        private string _baseDatosSeleccionada;
        private bool _allowInvalidCerts = true;
        private string _userName;
        private string _password;
        private string _mensajeError;
        private bool _isBusy;

        public LoginViewModel(
            SapServiceLayerService sapService,
            SapConfigService configService,
            IServiceProvider serviceProvider)
        {
            _sapService = sapService;
            _configService = configService;
            _serviceProvider = serviceProvider;

            BasesDatos = new ObservableCollection<string>();
            LoginCommand = new Command(async () => await EjecutarLoginAsync());
            _ = CargarConfiguracionYPreferenciasAsync();
        }

        public ObservableCollection<string> BasesDatos { get; }

        public string ServiceLayerUrl
        {
            get => _serviceLayerUrl;
            set { _serviceLayerUrl = value; OnPropertyChanged(); }
        }

        public string BaseDatosSeleccionada
        {
            get => _baseDatosSeleccionada;
            set { _baseDatosSeleccionada = value; OnPropertyChanged(); }
        }

        public string UserName
        {
            get => _userName;
            set { _userName = value; OnPropertyChanged(); }
        }

        public string Password
        {
            get => _password;
            set { _password = value; OnPropertyChanged(); }
        }

        public string MensajeError
        {
            get => _mensajeError;
            set { _mensajeError = value; OnPropertyChanged(); OnPropertyChanged(nameof(TieneError)); }
        }

        public bool TieneError => !string.IsNullOrWhiteSpace(MensajeError);

        public bool IsBusy
        {
            get => _isBusy;
            set { _isBusy = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsNotBusy)); }
        }

        public bool IsNotBusy => !IsBusy;

        public ICommand LoginCommand { get; }


        public async Task CargarConfiguracionYPreferenciasAsync()
        {
            try
            {
                var config = await _configService.ObtenerConfiguracionAsync();
                _allowInvalidCerts = config.AllowInvalidCerts;

                string userGuardado = Preferences.Default.Get("sap_user", string.Empty);
                string passGuardada = await SecureStorage.Default.GetAsync("sap_password") ?? string.Empty;
                string dbGuardada = Preferences.Default.Get("sap_db", string.Empty);

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    // Toma siempre la URL definida en sapconfig.json
                    ServiceLayerUrl = config.ServiceLayerUrl?.Trim() ?? string.Empty;
                    UserName = userGuardado;
                    Password = passGuardada;

                    BasesDatos.Clear();
                    if (config.Databases != null)
                    {
                        foreach (var db in config.Databases)
                        {
                            if (!string.IsNullOrWhiteSpace(db))
                                BasesDatos.Add(db.Trim());
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(dbGuardada) && BasesDatos.Contains(dbGuardada))
                        BaseDatosSeleccionada = dbGuardada;
                    else if (BasesDatos.Count > 0)
                        BaseDatosSeleccionada = BasesDatos[0];
                });
            }
            catch (Exception ex)
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    MensajeError = $"Error cargando sapconfig.json: {ex.Message}";
                });
            }
        }



        private async Task EjecutarLoginAsync()
        {
            MensajeError = string.Empty;

            if (string.IsNullOrWhiteSpace(ServiceLayerUrl) ||
                string.IsNullOrWhiteSpace(BaseDatosSeleccionada) ||
                string.IsNullOrWhiteSpace(UserName) ||
                string.IsNullOrWhiteSpace(Password))
            {
                MensajeError = "Completa todos los campos y selecciona una base de datos.";
                return;
            }

            IsBusy = true;
            try
            {
                _sapService.ConfigurarConexion(
                    ServiceLayerUrl.Trim(),
                    BaseDatosSeleccionada.Trim(),
                    UserName.Trim(),
                    Password,
                    allowInvalidCerts: _allowInvalidCerts);

                bool ok = await _sapService.LoginAsync();

                if (!ok)
                {
                    MensajeError = "No se obtuvo sesión válida (B1SESSION) desde SAP.";
                    return;
                }

                /*  Preferences.Default.Set("sap_url", ServiceLayerUrl.Trim());
                  Preferences.Default.Set("sap_db", BaseDatosSeleccionada.Trim());
                  Preferences.Default.Set("sap_user", UserName.Trim());
                  await SecureStorage.Default.SetAsync("sap_password", Password);

                  var salidaPage = _serviceProvider.GetRequiredService<SalidaMercaciasPage>();
                  var navPage = Application.Current?.MainPage as NavigationPage;
                  if (navPage != null)
                  {
                      await navPage.Navigation.PushAsync(salidaPage);
                  }
                  else if (Application.Current?.MainPage != null)
                  {
                      await Application.Current.MainPage.Navigation.PushAsync(salidaPage);
                  }*/

                Preferences.Default.Set("sap_url", ServiceLayerUrl.Trim());
                Preferences.Default.Set("sap_db", BaseDatosSeleccionada.Trim());
                Preferences.Default.Set("sap_user", UserName.Trim());
                await SecureStorage.Default.SetAsync("sap_password", Password);

                var menuPage = _serviceProvider.GetRequiredService<MenuPrincipalPage>();
                if (menuPage.BindingContext is MenuPrincipalViewModel menuVm)
                {
                    menuVm.Sociedad = BaseDatosSeleccionada.Trim();
                    menuVm.Usuario = UserName.Trim();
                }

                var navPage = Application.Current?.MainPage as NavigationPage;
                if (navPage != null)
                {
                    await navPage.Navigation.PushAsync(menuPage);
                }
                else if (Application.Current?.MainPage != null)
                {
                    await Application.Current.MainPage.Navigation.PushAsync(menuPage);
                }




            }
            catch (Exception ex)
            {
                MensajeError = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}