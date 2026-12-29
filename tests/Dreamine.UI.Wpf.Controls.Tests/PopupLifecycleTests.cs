using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Dreamine.MVVM.Interfaces;
using Dreamine.UI.Wpf.Controls.ViewRegion;

namespace Dreamine.UI.Wpf.Controls.Tests;

/// <summary>Exercises popup ownership, cancellation and dispatch on the WPF event loop.</summary>
[Collection("WPF resolver")]
public sealed class PopupLifecycleTests(WindowSession session)
{
    private sealed class Observer : IVisibilityAware
    {
        public bool Fail { get; set; }
        public int Hidden { get; private set; }
        public void OnShown() { }
        public void OnHidden()
        {
            ++Hidden;
            if (Fail) throw new InvalidOperationException("hidden callback failed");
        }
    }

    private static (ViewLoader.LoadedViewInfo View, PopupProbeViewModel Model) Load()
    {
        var info = ViewLoader.LoadViewWithViewModel(typeof(PopupProbeView).FullName! + "_Popup", false);
        return (info, Assert.IsType<PopupProbeViewModel>(info.FrameworkView!.DataContext));
    }

    private Task InSession(Func<PopupWindowManager, Window, Task> test) => session.Run(async () =>
    {
        var app = Application.Current;
        var style = new Style(typeof(Window));
        style.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
        var oldStyle = app.Resources[typeof(Window)];
        app.Resources[typeof(Window)] = style;
        var owner = new Window
        {
            ShowInTaskbar = false, ShowActivated = false, Width = 120, Height = 80,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000
        };
        var manager = new PopupWindowManager();
        app.MainWindow = owner;
        try { await test(manager, owner); }
        finally
        {
            if (oldStyle == null) app.Resources.Remove(typeof(Window));
            else app.Resources[typeof(Window)] = oldStyle;
            manager.CloseAll();
        }
    });

    /// <summary>Cancellation preserves ownership and suppresses a false hidden notification.</summary>
    [Fact]
    public Task FinalCloseReportsVetoAndCanBeRetried() => InSession(async (manager, owner) =>
    {
        owner.Show();
        const string key = nameof(FinalCloseReportsVetoAndCanBeRetried);
        var (view, model) = Load();
        manager.CreatePopup(key, view, 2, 2);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        manager.Show(key);
        var window = manager.Windows[key];
        Assert.True(window.IsVisible);
        var observer = new Observer();
        ViewSwitcher.RegisterViewModel(key, observer);
        static void Cancel(object? sender, CancelEventArgs args) => args.Cancel = true;
        window.Closing += Cancel;
        try
        {
            var failure = Assert.Throws<AggregateException>(manager.CloseAll);
            Assert.IsType<InvalidOperationException>(Assert.Single(failure.InnerExceptions));
            Assert.Same(window, manager.Windows[key]);
            Assert.True(window.IsVisible);
            Assert.Equal(0, observer.Hidden);
            Assert.Equal(0, model.DisposeCount);
            window.Closing -= Cancel;
            manager.Clear();
            Assert.Empty(manager.Windows);
            Assert.Equal(1, observer.Hidden);
            Assert.Equal(1, model.DisposeCount);
        }
        finally
        {
            window.Closing -= Cancel;
            ViewSwitcher.UnregisterViewModel(key, observer);
        }
    });

    /// <summary>A broken visibility listener cannot strand this popup or prevent other releases.</summary>
    [Fact]
    public Task FailingHiddenCallbackStillReleasesBothWindows() => InSession((manager, owner) =>
    {
        owner.Show();
        const string key = nameof(FailingHiddenCallbackStillReleasesBothWindows);
        var failed = Load();
        var other = Load();
        manager.CreatePopup(key, failed.View, 1, 1);
        manager.CreatePopup(key + "Second", other.View, 1, 1);
        var observer = new Observer { Fail = true };
        ViewSwitcher.RegisterViewModel(key, observer);
        try
        {
            var error = Assert.Throws<AggregateException>(manager.CloseAll);
            Assert.Equal("hidden callback failed", Assert.Single(error.InnerExceptions).Message);
            Assert.Equal(1, observer.Hidden);
            Assert.Equal(1, other.Model.DisposeCount);
            Assert.Equal(1, failed.Model.DisposeCount);
            Assert.Empty(manager.Windows);
            manager.CloseAll();
            Assert.Equal(1, observer.Hidden);
        }
        finally
        {
            observer.Fail = false;
            ViewSwitcher.UnregisterViewModel(key, observer);
        }
        return Task.CompletedTask;
    });

    /// <summary>The view dispatcher owns popup creation and subsequent replacement.</summary>
    [Fact]
    public Task FrameworkViewCreatedFromWorkerAndReplacedOnHost() => InSession(async (manager, owner) =>
    {
        owner.Show();
        var model = new object();
        var element = new Border { DataContext = model };
        using var info = new ViewLoader.LoadedViewInfo { FrameworkView = element };
        const string key = nameof(FrameworkViewCreatedFromWorkerAndReplacedOnHost);
        await Task.Run(() => manager.CreatePopup(key, info, 6, 8, centerOnScreen: true));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var first = manager.Windows[key];
        Assert.Same(owner.Dispatcher, first.Dispatcher);
        Assert.Same(owner, first.Owner);
        Assert.Same(model, first.DataContext);
        Assert.Same(element, first.Content);
        manager.SetPopupSize(key, 14, 12);
        manager.Show(key);
        Assert.Equal(14d, first.Width);
        Assert.Equal(12d, first.Height);
        Assert.InRange(Math.Abs(first.Left - (SystemParameters.PrimaryScreenWidth - first.Width) / 2), 0, 1);
        Assert.InRange(Math.Abs(first.Top - (SystemParameters.PrimaryScreenHeight - first.Height) / 2), 0, 1);
        var next = Load();
        manager.CreatePopup(key, next.View, 2, 2);
        Assert.NotSame(first, manager.Windows[key]);
        Assert.False(first.IsVisible);
        Assert.Single(manager.Windows);
        manager.CloseAll();
        Assert.Equal(1, next.Model.DisposeCount);
    });

    /// <summary>A normal close with a live owner hides and keeps the VM until final release.</summary>
    [Fact]
    public Task OwnerAllowsReopeningUntilFinalClosure() => InSession(async (manager, owner) =>
    {
        owner.Show();
        const string key = nameof(OwnerAllowsReopeningUntilFinalClosure);
        var item = Load();
        var other = Load();
        manager.CreatePopup(key, item.View, 2, 2);
        manager.CreatePopup(key + "2", other.View, 2, 2);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        manager.Show(key);
        manager.Show(key + "2");
        var w = manager.Windows[key];
        manager.HideAllExcept(key);
        Assert.True(w.IsVisible);
        Assert.False(manager.Windows[key + "2"].IsVisible);
        w.Close();
        Assert.False(w.IsVisible);
        Assert.Same(w, manager.Windows[key]);
        Assert.Equal(0, item.Model.DisposeCount);
        manager.Show(key);
        Assert.True(w.IsVisible);
        manager.Clear();
        Assert.Empty(manager.Windows);
        Assert.Equal(1, item.Model.DisposeCount);
        Assert.Equal(1, other.Model.DisposeCount);
    });

    /// <summary>Rejects an unusable view before retiring the current one.</summary>
    [Fact]
    public Task InvalidReplacementPreservesRegistration() => InSession((manager, _) =>
    {
        const string key = nameof(InvalidReplacementPreservesRegistration);
        var existing = Load();
        manager.CreatePopup(key, existing.View, 1, 1);
        var one = Assert.Single(manager.Windows).Value;
        using var invalid = new ViewLoader.LoadedViewInfo();
        Assert.Throws<InvalidOperationException>(() => manager.CreatePopup(key, invalid));
        Assert.Same(one, Assert.Single(manager.Windows).Value);
        Assert.Equal(0, existing.Model.DisposeCount);
        manager.CloseAll();
        Assert.Equal(1, existing.Model.DisposeCount);
        return Task.CompletedTask;
    });

    /// <summary>Moving a host transfers its close subscription and releases its hidden popup exactly once.</summary>
    [Fact]
    public Task OnlyCurrentWindowClosesTheTabPopup() => InSession(async (_, owner) =>
    {
        owner.Show();
        var initial = new Window { ShowInTaskbar = false, ShowActivated = false };
        var current = new Window { ShowInTaskbar = false, ShowActivated = false };
        using var tabs = new DreamineTabHost { UseSingletonView = false };
        initial.Content = tabs;
        initial.Show();
        current.Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var key = typeof(PopupProbeView).FullName!;
        var windows = PopupWindowManager.Instance.Windows;
        tabs.Items.Add(new DreamineTabHostItem { Content = key, Popup = true });
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var popup = windows[key];
        var vm = Assert.IsType<PopupProbeViewModel>(popup.DataContext);
        initial.Content = null;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        current.Content = tabs;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.Same(current, Window.GetWindow(tabs));
        initial.Close();
        Assert.Same(popup, windows[key]);
        Assert.Equal(0, vm.DisposeCount);
        tabs.SelectView = 1;
        current.Close();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.False(windows.ContainsKey(key));
        Assert.Equal(1, vm.DisposeCount);
        tabs.Dispose();
        Assert.Equal(1, vm.DisposeCount);
    });
}
