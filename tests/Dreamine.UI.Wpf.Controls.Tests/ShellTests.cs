using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Dreamine.UI.Wpf.Controls.MessageBox;
using Dreamine.UI.Wpf.Controls.Navigation;
using Dreamine.UI.Wpf.Localization;

namespace Dreamine.UI.Wpf.Controls.Tests;

/// <summary>Owns the STA, resource dictionary and message loop for window-level contracts.</summary>
public sealed class WindowSession : IAsyncLifetime
{
    private readonly TaskCompletionSource<Dispatcher> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Starts one application with the resources used by the sample.</summary>
    public Task InitializeAsync()
    {
        var thread = new Thread(() =>
        {
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Resources["LangProxy"] = new StaticLocalizationProxy();
                app.Startup += (_, _) => ready.TrySetResult(app.Dispatcher);
                app.Run();
                stopped.TrySetResult();
            }
            catch (Exception error)
            {
                ready.TrySetException(error);
                stopped.TrySetException(error);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>Executes a scenario and closes any surviving windows on their owning thread.</summary>
    public async Task Run(Func<Task> scenario)
    {
        var dispatcher = await ready.Task;
        await dispatcher.InvokeAsync(async () =>
        {
            try { await scenario(); }
            finally
            {
                foreach (var window in Application.Current.Windows.Cast<Window>().ToArray())
                    window.Close();
            }
        }).Task.Unwrap().WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>Stops the application, then waits for its dispatcher to finish.</summary>
    public async Task DisposeAsync()
    {
        if (ready.Task.IsCompletedSuccessfully && !stopped.Task.IsCompleted)
            await (await ready.Task).InvokeAsync(Application.Current.Shutdown);
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}

/// <summary>Exercises theme resolution, routed button clicks, delays and loaded navigation bars.</summary>
[Collection("WPF resolver")]
public sealed class ShellTests(WindowSession session)
{
    private static readonly string[] DialogChoices = { "Ok", "Yes", "No", "Cancel" };

    private static T HideFromDesktop<T>(T window) where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -20000;
        window.Top = -20000;
        window.Opacity = 0;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.Topmost = false;
        return window;
    }

    private static Button ButtonFor(Window box, string name) => Assert.IsType<Button>(box.FindName("Btn" + name));

    /// <summary>Every supported layout offers exactly its declared choices and returns the selected result.</summary>
    [Theory]
    [InlineData(MessageBoxButton.OK, MessageBoxImage.None, "Ok", "Ok", MessageBoxResult.OK, "🔔")]
    [InlineData(MessageBoxButton.OKCancel, MessageBoxImage.Warning, "Ok Cancel", "Cancel", MessageBoxResult.Cancel, "⚠️")]
    [InlineData(MessageBoxButton.YesNo, MessageBoxImage.Question, "Yes No", "No", MessageBoxResult.No, "❓")]
    [InlineData(MessageBoxButton.YesNoCancel, MessageBoxImage.Error, "Yes No Cancel", "Yes", MessageBoxResult.Yes, "❌")]
    [InlineData(MessageBoxButton.OK, MessageBoxImage.Information, "Ok", "Ok", MessageBoxResult.OK, "ℹ️")]
    public Task DialogReturnsVisibleChoice(MessageBoxButton buttons, MessageBoxImage icon, string visible,
        string click, MessageBoxResult result, string symbol) => session.Run(() =>
    {
        var box = HideFromDesktop(new DreamineMessageBoxWindow("Review", "Continue?", icon, buttons));
        box.Show();
        Assert.Equal("Review", Assert.IsType<TextBlock>(box.FindName("TxtTitle")).Text);
        Assert.Equal("Continue?", Assert.IsType<TextBlock>(box.FindName("TxtMessage")).Text);
        Assert.Equal(symbol, Assert.IsType<TextBlock>(box.FindName("TxtIcon")).Text);
        Assert.Equal(visible.Split(' '), DialogChoices.Where(n => ButtonFor(box, n).IsVisible));
        ButtonFor(box, click).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(result, box.Result);
        Assert.False(box.IsVisible);
        return Task.CompletedTask;
    });

    /// <summary>A timer can only confirm a displayed action and closing the dialog cancels the delay.</summary>
    [Fact]
    public Task TimersRespectAllowedActionsAndClosing() => session.Run(async () =>
    {
        var hidden = Timed(MessageBoxButton.OK, MessageBoxResult.Yes);
        var closed = Timed(MessageBoxButton.YesNo, MessageBoxResult.No);
        var enabled = Timed(MessageBoxButton.OKCancel, MessageBoxResult.None, 1);
        var valid = new[] { MessageBoxResult.OK, MessageBoxResult.Cancel, MessageBoxResult.Yes, MessageBoxResult.No }
            .Select(choice => (Choice: choice, Box: Timed(choice is MessageBoxResult.OK or MessageBoxResult.Cancel
                ? MessageBoxButton.OKCancel : MessageBoxButton.YesNo, choice))).ToArray();
        Assert.False(ButtonFor(enabled, "Ok").IsEnabled);
        Assert.Contains("(1)", ButtonFor(enabled, "Ok").Content.ToString());
        closed.Close();
        await Task.Delay(1250);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.True(ButtonFor(enabled, "Ok").IsEnabled && ButtonFor(enabled, "Cancel").IsEnabled);
        Assert.DoesNotContain("(1)", ButtonFor(enabled, "Ok").Content.ToString());
        Assert.Equal(MessageBoxResult.None, closed.Result);
        foreach (var pair in valid)
        {
            Assert.Equal(pair.Choice, pair.Box.Result);
            Assert.False(pair.Box.IsVisible);
        }
        Assert.True(hidden.IsVisible);
        Assert.Equal(MessageBoxResult.None, hidden.Result);
    });

    private static DreamineMessageBoxWindow Timed(MessageBoxButton buttons, MessageBoxResult choice, int enable = 0)
    {
        var box = HideFromDesktop(new DreamineMessageBoxWindow("Review", "Wait", MessageBoxImage.None,
            buttons, choice, 1, enable));
        box.Show();
        return box;
    }

    /// <summary>Default collections belong to one bar, including bars created before a window loads.</summary>
    [Fact]
    public Task NavigationBarsOwnTheirDefaultItems() => session.Run(() =>
    {
        var first = new DreamineNavigationBar();
        var second = new DreamineNavigationBar();
        var button = VsNavigationHelper.Create("First");
        first.ButtonDatas.Add(button);
        try
        {
            Assert.NotSame(first.ButtonDatas, second.ButtonDatas);
            Assert.DoesNotContain(button, second.ButtonDatas);
        }
        finally { first.ButtonDatas.Remove(button); }
        return Task.CompletedTask;
    });

    /// <summary>Selection respects membership, focus and the placement of the last visible button.</summary>
    [Fact]
    public Task NavigationUpdatesOnlyTheContainingBar() => session.Run(async () =>
    {
        var first = VsNavigationHelper.Create("first", minGrade: 2, isSelected: true);
        var action = VsNavigationHelper.Create("action", isFocusable: false);
        var last = VsNavigationHelper.Create("last");
        var hidden = VsNavigationHelper.Create("hidden", visibility: Visibility.Collapsed);
        var items = new ObservableCollection<ButtonData> { first, action, last, hidden };
        var other = VsNavigationHelper.Create("sibling", isSelected: true);
        var owner = new DreamineNavigationBar { OnceLogin = true, ButtonDatas = items };
        var sibling = new DreamineNavigationBar { ButtonDatas = new() { other } };
        var host = HideFromDesktop(new Window
        {
            Content = new StackPanel { Children = { owner, sibling } },
            Width = 620, Height = 260
        });
        owner.OnceLogin = false;
        host.Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.True(owner.IsLoaded && sibling.IsLoaded);
        Assert.Equal(2, first.MinimumGrade);
        Assert.Equal(4, action.Margin.Right);
        Assert.Equal(0, last.Margin.Right);
        foreach (var edge in new[] { NavigationBarPosition.Left, NavigationBarPosition.Right })
        {
            owner.Position = edge;
            Assert.Equal(4, first.Margin.Bottom);
            Assert.Equal(4, last.Margin.Bottom);
        }
        owner.Position = NavigationBarPosition.Bottom;
        DreamineNavigationBar.NotifyButtonClicked(last);
        Assert.True(last.IsSelected && other.IsSelected);
        Assert.False(first.IsSelected);
        DreamineNavigationBar.NotifyButtonClicked(action);
        Assert.True(last.IsSelected && other.IsSelected);
        Assert.False(action.IsSelected);
        items.Remove(last);
        Assert.Equal(0, action.Margin.Right);
        owner.ButtonDatas = new() { hidden };
        items.Add(last);
        owner.ButtonDatas.Clear();
        Assert.Empty(owner.ButtonDatas);
        var design = new DesignButtonDatas();
        Assert.Equal(10, design.Count);
        Assert.Equal(new Thickness(0), design[^1].Margin);
        Assert.Equal("Exit", design[^1].Content);
    });

    /// <summary>Input, collection, owner and timer registrations must not pin a detached navigation view.</summary>
    [Theory]
    [InlineData("unused")]
    [InlineData("shared")]
    [InlineData("owner")]
    [InlineData("timer")]
    public Task NavigationReleasesShortLivedViews(string kind) => session.Run(async () =>
    {
        var items = new ObservableCollection<ButtonData>();
        var host = HideFromDesktop(new Window { Width = 380, Height = 140 });
        host.Show();
        var candidate = DetachedBar(host, items, kind);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(candidate.IsAlive);
        GC.KeepAlive(items);
        GC.KeepAlive(host);
    });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DetachedBar(Window host, ObservableCollection<ButtonData> items, string kind)
    {
        var bar = new DreamineNavigationBar();
        if (kind != "unused")
        {
            if (kind == "shared") bar.ButtonDatas = items;
            if (kind == "timer") bar.AutoLogoutTimeout = 3600;
            if (kind == "owner")
            {
                host.Content = bar;
                host.UpdateLayout();
            }
            bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            host.Content = null;
            host.UpdateLayout();
        }
        return new WeakReference(bar);
    }

    /// <summary>Reloading restores shared collection updates, without callbacks while detached.</summary>
    [Fact]
    public Task ReactiveMarginsReconnectOnLoad() => session.Run(() =>
    {
        var a = VsNavigationHelper.Create("a");
        var data = new ObservableCollection<ButtonData> { a };
        var bar = new DreamineNavigationBar { ButtonDatas = data };
        for (var i = 0; i < 100; ++i)
        {
            bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            Assert.Equal(0, a.Margin.Right);
            data.Add(VsNavigationHelper.Create("next"));
            Assert.Equal(0, a.Margin.Right);
            bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(4, a.Margin.Right);
            data.RemoveAt(1);
            Assert.Equal(0, a.Margin.Right);
        }
        bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        return Task.CompletedTask;
    });

    /// <summary>Exercises logout via a real Dispatcher tick and checks the scope of the change.</summary>
    [Fact]
    public Task TimeoutHidesOwnedWindowsAndClearsGradesOnce() => session.Run(async () =>
    {
        var item = VsNavigationHelper.Create("restricted", minGrade: 2);
        item.Grade = 3;
        var bar = new DreamineNavigationBar { ButtonDatas = new() { item }, AutoLogoutTimeout = 1 };
        bar.InitializeOrResetLogoutTimer();
        var host = HideFromDesktop(new Window { Content = bar, Width = 380, Height = 140 });
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int logouts = 0;
        void Observe(object? sender, EventArgs args)
        {
            if (!ReferenceEquals(sender, bar)) return;
            ++logouts;
            completed.TrySetResult();
        }
        var resources = Application.Current.Resources;
        var key = typeof(DreamineMessageBoxWindow);
        var saved = resources[key];
        var silent = new Style(key);
        silent.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
        silent.Setters.Add(new Setter(Window.ShowInTaskbarProperty, false));
        silent.Setters.Add(new Setter(Window.ShowActivatedProperty, false));
        resources[key] = silent;
        DreamineNavigationBar.AutoLogoutOccurred += Observe;
        try
        {
            host.Show();
            var owned = HideFromDesktop(new Window { Owner = host, Width = 120, Height = 80 });
            owned.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            InputManager.Current.ProcessInput(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
                { RoutedEvent = Mouse.MouseMoveEvent, Source = bar });
            await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            bar.AutoLogoutTimeout = 0;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var box = Assert.Single(Application.Current.Windows.OfType<DreamineMessageBoxWindow>());
            ButtonFor(box, "Ok").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.True(host.IsVisible);
            Assert.False(owned.IsVisible);
            Assert.Equal(0, item.Grade);
            Assert.Equal(2, item.MinimumGrade);
            Assert.Equal(1, logouts);
        }
        finally
        {
            DreamineNavigationBar.AutoLogoutOccurred -= Observe;
            bar.AutoLogoutTimeout = 0;
            if (saved == null) resources.Remove(key);
            else resources[key] = saved;
        }
    });
}
