using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Frosty;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\Frosty_SingleInstance_Mutex_v1";
    private const string ActivateEventName = @"Local\Frosty_ActivateSettings_Event_v1";

    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWaitHandle;
    private volatile bool _isExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        _ownsMutex = createdNew;

        if (!createdNew)
        {
            SignalExistingInstance();
            Shutdown();
            return;
        }

        try
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            _activateWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _activateEvent,
                (_, timedOut) =>
                {
                    if (!timedOut && !_isExiting)
                    {
                        ActivateRunningInstance();
                    }
                },
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to register single-instance activation event", ex);
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        base.OnStartup(e);
    }

    private static void SignalExistingInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ActivateEventName, out EventWaitHandle? evt))
            {
                using (evt)
                {
                    evt.Set();
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to signal existing Frosty instance", ex);
        }
    }

    private void ActivateRunningInstance()
    {
        try
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_isExiting) return;
                if (MainWindow is MainWindow mw)
                {
                    mw.ActivateFromSecondInstance();
                }
            });
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to activate running instance", ex);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLogger.Error("Unhandled dispatcher exception", e.Exception);
        CleanupTrayBeforeCrash();
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        AppLogger.Error(
            $"Unhandled domain exception (IsTerminating={e.IsTerminating})",
            e.ExceptionObject as Exception);
        CleanupTrayBeforeCrash();
    }

    private void CleanupTrayBeforeCrash()
    {
        try
        {
            if (Dispatcher.CheckAccess())
            {
                if (MainWindow is MainWindow mw)
                {
                    mw.EmergencyCleanup();
                }
            }
            else if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
            {
                Dispatcher.Invoke(
                    () =>
                    {
                        if (MainWindow is MainWindow mw)
                        {
                            mw.EmergencyCleanup();
                        }
                    },
                    DispatcherPriority.Send,
                    CancellationToken.None,
                    TimeSpan.FromMilliseconds(300));
            }
        }
        catch
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _isExiting = true;
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;

        try
        {
            _activateWaitHandle?.Unregister(null);
            _activateWaitHandle = null;
        }
        catch
        {
        }

        _activateEvent?.Dispose();
        _activateEvent = null;

        if (_instanceMutex != null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch
                {
                }
            }
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }

        base.OnExit(e);
    }
}
