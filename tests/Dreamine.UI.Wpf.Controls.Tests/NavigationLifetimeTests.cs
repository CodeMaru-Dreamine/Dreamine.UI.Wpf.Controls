using System.Windows;
using System.Windows.Controls;
using Dreamine.MVVM.Core;
using Dreamine.MVVM.Interfaces;
using Dreamine.MVVM.ViewModels;
using Dreamine.UI.Wpf.Controls.ViewRegion;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed partial class ViewLifetimeTests
{
    private static readonly string[] ShownTrace = { "activate", "shown" };

    /// <summary>A popup replacement ends its predecessor, and ordinary hide and show preserve ownership.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task ReplacingAPopupTransfersOnlyTheNewLifetime() => Run(() =>
    {
        var manager = new PopupWindowManager();
        var type = typeof(PopupProbeView).FullName! + "_Popup";
        using var first = ViewLoader.LoadViewWithViewModel(type, false);
        using var second = ViewLoader.LoadViewWithViewModel(type, false);
        var retired = Assert.IsType<PopupProbeViewModel>(first.FrameworkView!.DataContext);
        var current = Assert.IsType<PopupProbeViewModel>(second.FrameworkView!.DataContext);
        try
        {
            manager.CreatePopup("slot", first, 1, 1);
            var original = manager.Windows["slot"];
            manager.CreatePopup("slot", second, 1, 1, centerOnScreen: true);
            Assert.Equal(1, retired.DisposeCount);
            Assert.Equal(0, current.DisposeCount);
            var window = manager.Windows["slot"];
            Assert.NotSame(original, window);
            Assert.Same(current, window.DataContext);
            manager.SetPopupSize("slot", 2, 3);
            Assert.Equal(2, window.Width);
            Assert.Equal(3, window.Height);
            manager.Show("slot");
            manager.HideAllExcept("slot");
            Assert.True(window.IsVisible);
            manager.HideAllExcept("other");
            Assert.False(window.IsVisible);
            manager.Show("slot");
            Assert.True(window.IsVisible);
            Assert.Equal(0, current.DisposeCount);
        }
        finally { manager.CloseAll(); }
        Assert.Empty(manager.Windows);
        Assert.Equal(1, current.DisposeCount);
        Assert.Equal(1, retired.DisposeCount);
    });

    /// <summary>A failure during presentation closes and releases the popup without replacing the original error.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task ShownFailureEndsTransferredLifetime() => Run(() =>
    {
        var manager = new PopupWindowManager();
        using var view = ViewLoader.LoadViewWithViewModel(typeof(PopupProbeView).FullName! + "_Popup", false);
        var owner = Assert.IsType<PopupProbeViewModel>(view.FrameworkView!.DataContext);
        var observer = new UnavailablePopup();
        ViewSwitcher.RegisterViewModel("failing-popup", observer);
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                manager.CreatePopup("failing-popup", view, 1, 1));
            Assert.Same(observer.Error, error);
            Assert.Empty(manager.Windows);
            Assert.Equal(1, observer.Hidden);
            Assert.Equal(1, owner.DisposeCount);
        }
        finally
        {
            ViewSwitcher.UnregisterViewModel("failing-popup", observer);
            manager.CloseAll();
        }
    });

    /// <summary>A failing data context cannot leak its transient model or hide the assignment error.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task FailedContextAssignmentReleasesItsOwner() => Run(() =>
    {
        var service = new WindowService();
        DMContainer.RegisterSingleton(service);
        var error = Assert.Throws<InvalidOperationException>(() =>
            ViewLoader.LoadViewWithViewModel(typeof(RejectContextView).FullName!, false));
        Assert.Equal("assignment refused", error.Message);
        Assert.Equal("context cleanup", Assert.IsType<InvalidOperationException>(
            error.Data["Dreamine.Wpf.Dispose"]).Message);
        Assert.Equal(1, Assert.Single(service.Instances).DisposeCount);
    });

    /// <summary>Repeating a switch on an already visible popup does not duplicate activation.</summary>
    /// <returns>STA completion.</returns>
    [Fact]
    public Task SwitchReentryKeepsOneActivationPerVisibilityInterval() => Run(() =>
    {
        var observer = new LifecycleObserver();
        var window = new Window
        {
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None,
            Width = 1, Height = 1, Left = -20000, Top = -20000
        };
        var windows = new Dictionary<string, Window> { ["topic"] = window };
        var views = new Dictionary<string, FrameworkElement> { ["main"] = new Border() };
        ViewSwitcher.RegisterViewModel("topic", observer);
        try
        {
            new ViewSwitcher(windows, views, false).Switch("topic", false);
            Assert.Empty(observer.Calls);
            var switcher = new ViewSwitcher(windows, views, true);
            switcher.Switch("topic", false);
            switcher.Switch("topic", false);
            Assert.Equal("topic", ViewSwitcher.CurrentPopupName);
            Assert.Equal(ShownTrace, observer.Calls);
            switcher.Switch("main", false);
            switcher.Switch("main", false);
            Assert.Equal(FullVisibilityTrace, observer.Calls);
        }
        finally
        {
            ViewSwitcher.UnregisterViewModel("topic", observer);
            window.Close();
        }
    });

    private sealed class UnavailablePopup : IVisibilityAware
    {
        internal int Hidden { get; private set; }
        internal InvalidOperationException Error { get; } = new("not ready");
        public void OnShown() => throw Error;
        public void OnHidden() => ++Hidden;
    }
}

internal sealed class RejectContextView : UserControl
{
    /// <summary>Rejects model attachment to exercise rollback after construction.</summary>
    public RejectContextView()
    {
        DataContextChanged += (_, change) =>
        {
            if (change.NewValue is RejectContextViewModel)
                throw new InvalidOperationException("assignment refused");
        };
    }
}

internal sealed class RejectContextViewModel : ViewModelBase, IDisposable
{
    private readonly TransientViewModel _owned;
    /// <summary>Creates a tracked resource under test.</summary>
    /// <param name="service">The instance tracker.</param>
    public RejectContextViewModel(WindowService service) => _owned = new TransientViewModel(service);
    /// <summary>Releases the resource then fails to exercise secondary exception handling.</summary>
    public void Dispose()
    {
        _owned.Dispose();
        throw new InvalidOperationException("context cleanup");
    }
}
