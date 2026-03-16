using System.Configuration;
using System.Data;
using System.Windows;

namespace TesseraLauncher;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Manejar excepciones no controladas
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        
        base.OnStartup(e);
    }

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"Error no controlado: {e.ExceptionObject}", "Error crítico", 
            MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"Error en el Dispatcher: {e.Exception.Message}", "Error", 
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}

