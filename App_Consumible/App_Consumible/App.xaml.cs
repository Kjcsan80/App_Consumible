using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using App_Consumible.Vistas;

namespace App_Consumible
{
    public partial class App : Application
    {
        private readonly IServiceProvider _serviceProvider;

        public App(IServiceProvider serviceProvider)
        {
            InitializeComponent();
            _serviceProvider = serviceProvider;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var loginPage = _serviceProvider.GetRequiredService<LoginPage>();
            return new Window(new NavigationPage(loginPage));
        }
    }
}