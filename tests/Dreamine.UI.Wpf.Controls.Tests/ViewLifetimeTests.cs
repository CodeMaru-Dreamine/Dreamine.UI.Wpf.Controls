using System.Windows;
using System.Windows.Controls;
using Dreamine.MVVM.Core;
using Dreamine.MVVM.Interfaces;
using Dreamine.MVVM.ViewModels;
using Dreamine.UI.Wpf.Controls.ViewRegion;

namespace Dreamine.UI.Wpf.Controls.Tests;

/// <summary>Serializes use of the global resolver.</summary>
[CollectionDefinition("WPF resolver", DisableParallelization = true)]
public sealed class WpfResolverCollection : ICollectionFixture<WindowSession> { }

/// <summary>Exercises ownership, navigation and factory errors through public entry points.</summary>
[Collection("WPF resolver")]
public sealed partial class ViewLifetimeTests(WindowSession session)
{
    private static readonly string[] FullVisibilityTrace = { "activate", "shown", "hidden", "deactivate" };

    /// <summary>View and transient VM dependencies must both come from the configured resolver.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task InjectsBothConstructors() => Run(() =>
    {
        var service = new WindowService();
        DMContainer.RegisterSingleton(service);
        var first = ViewLoader.LoadViewWithViewModel(typeof(TransientView).FullName!, false);
        var second = ViewLoader.LoadViewWithViewModel(typeof(TransientView).FullName!, false);
        var firstView = Assert.IsType<TransientView>(first.FrameworkView);
        var secondView = Assert.IsType<TransientView>(second.FrameworkView);
        Assert.Same(service, firstView.Service);
        var vm = Assert.IsType<TransientViewModel>(firstView.DataContext);
        Assert.Same(service, vm.Service);
        Assert.NotSame(vm, secondView.DataContext);
        Assert.NotEqual(first.UniqueKey, second.UniqueKey);
        first.Dispose();
        first.Dispose();
        Assert.Equal(1, vm.DisposeCount);
        Assert.Equal(0, Assert.IsType<TransientViewModel>(secondView.DataContext).DisposeCount);
        second.Dispose();
    });

    /// <summary>DI objects are borrowed even when their host closes twice.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task LeavesContainerOwnedInstanceAlive() => Run(() =>
    {
        DMContainer.RegisterSingleton<TransientViewModel>();
        var loaded = ViewLoader.LoadViewWithViewModel(typeof(TransientView).FullName!, true);
        var vm = DMContainer.Resolve<TransientViewModel>();
        Assert.Same(vm, loaded.FrameworkView!.DataContext);
        loaded.Dispose();
        Assert.Equal(0, vm.DisposeCount);
        DMContainer.Reset();
        Assert.Equal(1, vm.DisposeCount);
    });

    /// <summary>Failure placeholders must not attach an unrelated view model or retry the factory.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task FactoryErrorNeverCreatesAnOwnerlessViewModel() => Run(() =>
    {
        var calls = 0;
        var service = new WindowService();
        DMContainer.RegisterSingleton(service);
        DMContainer.Register<TransientView>(() =>
        {
            ++calls;
            throw new InvalidOperationException("factory failure");
        });
        var loaded = ViewLoader.LoadViewWithViewModel(typeof(TransientView).FullName!, false);
        var error = Assert.IsType<TextBlock>(loaded.FrameworkView);
        Assert.Contains("factory failure", error.Text);
        Assert.Null(error.DataContext);
        Assert.Equal(1, calls);
        Assert.Empty(service.Instances);
    });

    /// <summary>Removing an item from a live tab host ends the owned lifetime, hiding does not.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task TabRebuildEndsOnlyRemovedViewModels() => Run(() =>
    {
        var service = new WindowService();
        DMContainer.RegisterSingleton(service);
        var tabs = new DreamineTabHost { UseSingletonView = false };
        tabs.Items.Add(new DreamineTabHostItem { Content = typeof(TransientView).FullName });
        var vm = Assert.Single(service.Instances);
        tabs.Visibility = Visibility.Collapsed;
        tabs.Visibility = Visibility.Visible;
        Assert.Equal(0, vm.DisposeCount);
        tabs.Items.Clear();
        Assert.Equal(1, vm.DisposeCount);
    });

    /// <summary>Deleting a stale registration must not remove its replacement or invoke a disposed VM.</summary>
    [Fact]
    public void UnregistersByKeyAndIdentity()
    {
        const string name = nameof(UnregistersByKeyAndIdentity);
        var first = new LifecycleObserver();
        var latest = new LifecycleObserver();
        ViewSwitcher.RegisterViewModel(name, first);
        ViewSwitcher.RegisterViewModel(name, latest);
        Assert.False(ViewSwitcher.UnregisterViewModel(name, first));
        ViewSwitcher.NotifyShown(name);
        ViewSwitcher.NotifyHidden(name);
        Assert.True(ViewSwitcher.UnregisterViewModel(name, latest));
        Assert.False(ViewSwitcher.UnregisterViewModel(name, latest));
        ViewSwitcher.NotifyShown(name);
        ViewSwitcher.NotifyHidden(name);
        Assert.Empty(first.Calls);
        Assert.Equal(FullVisibilityTrace, latest.Calls);
    }

    /// <summary>Clearing must also close hidden popups and release their owned view models.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task ClearingHiddenPopupEndsTheOwnedLifetime() => Run(() =>
    {
        var manager = new PopupWindowManager();
        var view = ViewLoader.LoadViewWithViewModel(typeof(PopupProbeView).FullName! + "_Popup", false);
        var vm = Assert.IsType<PopupProbeViewModel>(view.FrameworkView!.DataContext);
        manager.CreatePopup("probe", view, 1, 1);
        Assert.Equal(0, vm.DisposeCount);
        Assert.Single(manager.Windows);
        manager.Clear();
        manager.CloseAll();
        Assert.Empty(manager.Windows);
        Assert.Equal(1, vm.DisposeCount);
    });

    /// <summary>Detaching the host must release every owned VM even when one fails disposal.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task ReleasesOtherViewsWhenOneFails() => CheckReleaseFailures(1);

    /// <summary>All failing views report their exceptions after the host attempts every cleanup.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task ReportsEveryOwnedViewFailureOnce() => CheckReleaseFailures(2);

    private Task CheckReleaseFailures(int failureCount) => Run(() =>
    {
        var tabs = new DreamineTabHost { UseSingletonView = false };
        var service = new WindowService();
        DMContainer.RegisterSingleton(service);
        tabs.Items.Add(new DreamineTabHostItem { Content = typeof(TransientView).FullName });
        tabs.Items.Add(new DreamineTabHostItem { Content = typeof(TransientView).FullName });
        var live = service.Instances.Where(vm => vm.DisposeCount == 0).ToList();
        Assert.Equal(2, live.Count);
        foreach (var model in live.Take(failureCount))
            model.Fail = true;
        var error = Assert.Throws<AggregateException>(tabs.Dispose);
        Assert.Equal(Enumerable.Repeat("cleanup", failureCount),
            error.InnerExceptions.Select(failure => Assert.IsType<InvalidOperationException>(failure).Message));
        Assert.All(live, vm => Assert.Equal(1, vm.DisposeCount));
        tabs.Dispose();
        Assert.All(live, vm => Assert.Equal(1, vm.DisposeCount));
    });

    private sealed class LifecycleObserver : IActivatable, IVisibilityAware
    {
        internal List<string> Calls { get; } = new();
        public void Activate() => Calls.Add("activate");
        public void Deactivate() => Calls.Add("deactivate");
        public void OnShown() => Calls.Add("shown");
        public void OnHidden() => Calls.Add("hidden");
    }

    private Task Run(Action action) => session.Run(() =>
    {
        DMContainer.Reset();
        try { action(); }
        finally { DMContainer.Reset(); }
        return Task.CompletedTask;
    });
}

internal sealed class WindowService
{
    internal List<TransientViewModel> Instances { get; } = new();
}

internal sealed class TransientView : UserControl
{
    public TransientView(WindowService service) => Service = service;
    internal WindowService Service { get; }
}

internal sealed class TransientViewModel : ViewModelBase, IDisposable
{
    public TransientViewModel(WindowService service)
    {
        Service = service;
        service.Instances.Add(this);
    }

    internal WindowService Service { get; }
    internal int DisposeCount { get; private set; }
    internal bool Fail { get; set; }
    public void Dispose()
    {
        ++DisposeCount;
        if (Fail) throw new InvalidOperationException("cleanup");
    }
}

internal sealed class PopupProbeView : UserControl { }
internal sealed class PopupProbeViewModel : ViewModelBase, IDisposable
{
    internal int DisposeCount { get; private set; }
    public void Dispose() => ++DisposeCount;
}
