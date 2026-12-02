using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Dighouse;

/// State a screen watches. Swift's ObservableObject and @Published do this on the Mac.
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// Changes are told on the thread the object was made on (the window's), whichever thread makes them.
    readonly SynchronizationContext? home = SynchronizationContext.Current;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Changed(name);
        return true;
    }

    protected void Changed([CallerMemberName] string? name = null)
    {
        if (PropertyChanged is not { } told) return;
        if (home is null || SynchronizationContext.Current == home) told(this, new PropertyChangedEventArgs(name));
        else home.Post(_ => told(this, new PropertyChangedEventArgs(name)), null);
    }

    /// Run on the object's own thread: now when already there, else as soon as it is free.
    protected void OnHome(Action action)
    {
        if (home is null || SynchronizationContext.Current == home) action(); else home.Post(_ => action(), null);
    }
}
