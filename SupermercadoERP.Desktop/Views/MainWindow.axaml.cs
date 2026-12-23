using Avalonia.Controls;
using Avalonia.Input;
using SupermercadoERP.Desktop.ViewModels;

namespace SupermercadoERP.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        KeyDown += OnWindowKeyDown;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2)
        {
            var txt = this.FindControl<TextBox>("TxtBuscarPos");
            if (txt is not null && txt.IsVisible)
            {
                txt.Focus();
                txt.SelectAll();
                e.Handled = true;
            }
        }
        else if ((e.Key == Key.F4 || e.Key == Key.F8) && DataContext is MainWindowViewModel vmCobrar && vmCobrar.EstaAutenticado)
        {
            if (vmCobrar.CobrarCommand.CanExecute(null))
                vmCobrar.CobrarCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F9 && DataContext is MainWindowViewModel vmCajon && vmCajon.EstaAutenticado)
        {
            if (vmCajon.AbrirCajonDineroCommand.CanExecute(null))
                vmCajon.AbrirCajonDineroCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F10 && DataContext is MainWindowViewModel vmPrint && vmPrint.EstaAutenticado)
        {
            if (vmPrint.ImprimirTicketTermicoSeleccionadoCommand.CanExecute(null))
                vmPrint.ImprimirTicketTermicoSeleccionadoCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && DataContext is MainWindowViewModel vmEsc)
        {
            vmEsc.CerrarModalesCommand.Execute(null);
            e.Handled = true;
        }
    }
}
