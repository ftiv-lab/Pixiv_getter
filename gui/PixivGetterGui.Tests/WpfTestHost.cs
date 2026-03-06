using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace PixivGetterGui.Tests;

internal static class WpfTestHost
{
    private static readonly Lazy<Dispatcher> DispatcherHost = new(CreateDispatcher, LazyThreadSafetyMode.ExecutionAndPublication);

    public static void Run(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        Exception? exception = null;
        DispatcherHost.Value.Invoke(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });

        if (exception is not null)
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }
    }

    private static Dispatcher CreateDispatcher()
    {
        Dispatcher? dispatcher = null;
        Exception? startupException = null;
        using var started = new ManualResetEventSlim(false);

        var thread = new Thread(() =>
        {
            try
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                if (Application.Current is null)
                {
                    var app = new App
                    {
                        ShutdownMode = ShutdownMode.OnExplicitShutdown,
                    };
                    app.InitializeComponent();
                }

                started.Set();
                Dispatcher.Run();
            }
            catch (Exception ex)
            {
                startupException = ex;
                started.Set();
            }
        });

        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        started.Wait();

        if (startupException is not null)
        {
            ExceptionDispatchInfo.Capture(startupException).Throw();
        }

        return dispatcher ?? throw new InvalidOperationException("Failed to initialize WPF test dispatcher.");
    }
}
