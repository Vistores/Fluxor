using System.Windows;
using System.IO;
namespace Fluxor.App;
public partial class App : Application
{
    internal bool TestHost {get;init;}
    EventWaitHandle? _signal;
    RegisteredWaitHandle? _listener;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if(TestHost)return;
        _signal=new(false,EventResetMode.AutoReset,@"Local\Fluxor.0.3.0",out bool first);
        if(!first){_signal.Set();Shutdown();return;}
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Fluxor","v0.3.0");
        var library=new Library(folder);
        var shell=new Shell(library);
        MainWindow=shell;
        _listener=ThreadPool.RegisterWaitForSingleObject(_signal,(_,_)=>Dispatcher.BeginInvoke(shell.RestoreWindow),null,Timeout.Infinite,false);
        shell.Show();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        _listener?.Unregister(null);_signal?.Dispose();base.OnExit(e);
    }
}
