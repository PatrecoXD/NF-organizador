using System.Windows;
namespace NF.Desktop;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var smoke=e.Args.Contains("--smoke-test",StringComparer.Ordinal);
        try
        {
            var window=new MainWindow(); MainWindow=window;
            if(smoke)
                window.Loaded+=(_,_)=>window.Dispatcher.BeginInvoke(new Action(()=>
                {
                    try { window.SmokeTest(); Shutdown(0); }
                    catch { Shutdown(1); }
                }));
            window.Show();
        }
        catch(Exception ex)
        {
            if(!smoke)MessageBox.Show(ex.Message,"NF-organizador",MessageBoxButton.OK,MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
