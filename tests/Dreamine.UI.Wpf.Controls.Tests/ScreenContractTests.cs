using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Dreamine.UI.Wpf.Controls.MessageBox;
using Dreamine.UI.Wpf.Controls.ViewRegion;
using Dreamine.UI.Wpf.Controls.VsCustomControls;

namespace Dreamine.UI.Wpf.Controls.Tests;

/// <summary>Tests the public message dispatcher and the actual selector XAML on the application thread.</summary>
[Collection("WPF resolver")]
public sealed class ScreenContractTests(WindowSession session)
{
    private static readonly string[] ExpectedDialogResults = { "first-OK", "second-OK" };
    private static readonly string[] DisabledCommandTrace = { "event", "check" };
    private static readonly string[] EnabledCommandTrace = { "event", "check", "execute" };

    private sealed class DialogHost : IDisposable
    {
        private readonly ResourceDictionary resources = Application.Current.Resources;
        private readonly Type type = typeof(DreamineMessageBoxWindow);
        private readonly object? saved;

        internal DialogHost()
        {
            saved = resources[type];
            var style = new Style(type);
            style.Setters.Add(new Setter(UIElement.OpacityProperty, 0d));
            style.Setters.Add(new Setter(Window.ShowActivatedProperty, false));
            style.Setters.Add(new Setter(Window.ShowInTaskbarProperty, false));
            style.Setters.Add(new EventSetter(FrameworkElement.LoadedEvent, new RoutedEventHandler(CloseOnceLoaded)));
            resources[type] = style;
        }

        private static void CloseOnceLoaded(object sender, RoutedEventArgs args)
        {
            if (sender is not DreamineMessageBoxWindow box || !ReferenceEquals(args.OriginalSource, box)) return;
            box.Topmost = false;
            box.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (box.IsVisible && box.FindName("BtnOk") is Button button)
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            });
        }

        /// <summary>Restores the application style after the test.</summary>
        public void Dispose()
        {
            if (saved == null) resources.Remove(type);
            else resources[type] = saved;
        }
    }

    /// <summary>A background caller receives the result of the synchronous dialog on the application thread.</summary>
    [Fact]
    public Task SynchronousMessageDispatchesFromWorker() => session.Run(async () =>
    {
        using var windows = new DialogHost();
        var answer = await Task.Run(() => DreamineMessageBox.Show(
            "Read only", autoClick: MessageBoxResult.OK, autoClickDelaySeconds: 2));
        Assert.Equal(MessageBoxResult.OK, answer);
        Assert.Empty(Application.Current.Windows.OfType<DreamineMessageBoxWindow>());
    });

    /// <summary>An intervening request must not erase the first pending message from duplicate detection.</summary>
    [Fact]
    public Task InterleavedMessagesRemainUniqueUntilDismissed() => session.Run(async () =>
    {
        using var windows = new DialogHost();
        var results = new List<string>();
        void Queue(string body, string id) => DreamineMessageBox.ShowAsync(body,
            callback: result => results.Add(id + "-" + result),
            autoClick: MessageBoxResult.OK, autoClickDelaySeconds: 2);
        Queue("one", "first");
        Queue("two", "second");
        Queue("one", "duplicate");
        await DrainAsync(2);
        Assert.Equal(ExpectedDialogResults, results.OrderBy(s => s));
        Queue("one", "reopened");
        Queue("one", "second-duplicate");
        await DrainAsync(3);
        Assert.Equal("reopened-OK", results.Last());
        Assert.Equal(3, results.Count);

        async Task DrainAsync(int count)
        {
            var until = DateTime.UtcNow.AddSeconds(9);
            do
            {
                await Task.Delay(15);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                if (results.Count >= count && !Application.Current.Windows.OfType<DreamineMessageBoxWindow>().Any()) return;
            } while (DateTime.UtcNow < until);
            throw new TimeoutException("Dialog did not complete");
        }
    });

    /// <summary>The fallback region preserves the reason and wraps long diagnostics.</summary>
    [Fact]
    public Task PlaceholderDisplaysFullFailureReason() => session.Run(() =>
    {
        var reason = new string('x', 200);
        var text = Assert.IsType<TextBlock>(new PlaceholderView(reason).Content);
        Assert.Equal(reason, text.Text);
        Assert.Equal(TextWrapping.Wrap, text.TextWrapping);
        Assert.Equal(TextAlignment.Center, text.TextAlignment);
        return Task.CompletedTask;
    });

    private static Window Mount(FrameworkElement content)
    {
        var owner = new Window
        {
            Content = content, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false,
            Opacity = 0, Width = 640, Height = 250
        };
        owner.Show();
        owner.UpdateLayout();
        return owner;
    }

    /// <summary>Explicit radio groups disambiguate two selectors with the same label.</summary>
    [Fact]
    public Task GroupNameOverridesCaptionAndCanChangeWhileLoaded() => session.Run(() =>
    {
        var first = new DreamineCheckSelector { CheckText = "Axis", GroupName = "first", IsChecked = true };
        var second = new DreamineCheckSelector { CheckText = "Axis", GroupName = "second", IsChecked = true };
        Mount(new StackPanel { Children = { first, second } });
        var left = Assert.IsType<DreamineRadioButton>(first.FindName("PART_RadioLeft"));
        var right = Assert.IsType<DreamineRadioButton>(second.FindName("PART_RadioRight"));
        Assert.Equal("first", left.GroupName);
        Assert.Equal("second", right.GroupName);
        left.SetCurrentValue(RadioButton.IsCheckedProperty, true);
        right.SetCurrentValue(RadioButton.IsCheckedProperty, true);
        Assert.True(left.IsChecked);
        Assert.True(right.IsChecked);
        second.GroupName = "updated";
        second.CheckText = "renamed";
        Assert.Equal("updated", right.GroupName);
        second.ClearValue(DreamineCheckSelector.GroupNameProperty);
        Assert.Equal("renamed", right.GroupName);
        return Task.CompletedTask;
    });

    /// <summary>Restoring the previous side must preserve application bindings through repeated toggles.</summary>
    [Fact]
    public Task SelectorKeepsExternalTwoWayBindings() => session.Run(() =>
    {
        var element = new DreamineCheckSelector { IsChecked = true };
        var source = new DreamineCheckSelector { IsRightChecked = true };
        foreach (var dp in new[] { DreamineCheckSelector.IsLeftCheckedProperty, DreamineCheckSelector.IsRightCheckedProperty })
            element.SetBinding(dp, new Binding(dp.Name) { Source = source, Mode = BindingMode.TwoWay });
        Mount(element);
        var check = Assert.IsType<DreamineCheckBox>(element.FindName("PART_CheckBox"));
        for (int i = 0; i < 10; i++)
        {
            check.SetCurrentValue(CheckBox.IsCheckedProperty, false);
            Assert.False(element.IsRightChecked);
            Assert.False(source.IsRightChecked);
            Assert.True(BindingOperations.IsDataBound(element, DreamineCheckSelector.IsRightCheckedProperty));
            Assert.True(BindingOperations.IsDataBound(element, DreamineCheckSelector.IsLeftCheckedProperty));
            check.SetCurrentValue(CheckBox.IsCheckedProperty, true);
            Assert.True(element.IsRightChecked);
            Assert.True(source.IsRightChecked);
        }
        return Task.CompletedTask;
    });

    private sealed class ChoiceCommand(Func<object?, bool> allow, Action<object?> action) : ICommand
    {
        /// <inheritdoc/>
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        /// <inheritdoc/>
        public bool CanExecute(object? parameter) => allow(parameter);
        /// <inheritdoc/>
        public void Execute(object? parameter) => action(parameter);
    }

    /// <summary>Checks the parameter, event order, disabled case and Enter handling using the real text field.</summary>
    [Fact]
    public Task AxisInputDeliversOnlyEligibleCommands() => session.Run(() =>
    {
        var control = new DreamineCheckSelector { IsChecked = true, IsLeftChecked = true };
        Mount(control);
        var field = Assert.IsType<TextBox>(control.FindName("PART_AxisMaxBox"));
        var seen = new List<string>();
        bool enabled = false;
        control.ValueChanged += (s, _) => { Assert.Same(control, s); seen.Add("event"); };
        control.Command = new ChoiceCommand(p => { Assert.Same(control, p); seen.Add("check"); return enabled; },
            p => { Assert.Same(control, p); seen.Add("execute"); });
        field.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.Equal(DisabledCommandTrace, seen);
        seen.Clear();
        enabled = true;
        foreach (var key in new[] { Key.Space, Key.Enter })
            field.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(field)!, 0, key)
                { RoutedEvent = Keyboard.KeyDownEvent });
        Assert.Equal(EnabledCommandTrace, seen);
        return Task.CompletedTask;
    });

    /// <summary>Replacing a command during its eligibility check cannot execute a different unchecked command.</summary>
    [Fact]
    public Task AxisCheckCannotAuthorizeAReplacement() => session.Run(() =>
    {
        var control = new DreamineCheckSelector { IsChecked = true };
        Mount(control);
        var field = Assert.IsType<TextBox>(control.FindName("PART_AxisMaxBox"));
        int original = 0, replaced = 0;
        var replacement = new ChoiceCommand(_ => false, _ => replaced++);
        control.Command = new ChoiceCommand(_ => { control.Command = replacement; return true; }, _ => original++);
        field.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.Same(replacement, control.Command);
        Assert.Equal(0, replaced);
        Assert.Equal(0, original);
        return Task.CompletedTask;
    });
}
