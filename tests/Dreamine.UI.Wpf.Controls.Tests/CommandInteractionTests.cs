using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using SelectionSnapshot = Dreamine.UI.Wpf.Controls.DreamineComboBox.DreamineComboBoxCommandContext;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed partial class ViewLifetimeTests
{
    private static readonly string[] PaletteItems = { "red", "blue" };

    /// <summary>Replacing a bound command repeatedly must not multiply input callbacks.</summary>
    [Theory]
    [InlineData("list")]
    [InlineData("radio")]
    [InlineData("caption")]
    [InlineData("editor")]
    [InlineData("check")]
    [InlineData("label")]
    [InlineData("choice")]
    public Task RebindingRoutesOneMouseEventToExactlyOneCommand(string kind) => Run(() =>
    {
        var (target, trigger, bind, parameter) = Input(kind);
        var first = new Recorder();
        var second = new Recorder();
        trigger(target, string.Empty);
        bind(target, first);
        MouseEvent(target);
        Assert.Empty(first.Calls);
        trigger(target, " unused, PREVIEWmouseUP ,  ");
        var original = MouseEvent(target);
        var call = Assert.Single(first.Calls);
        if (kind == "choice")
            Assert.Same(original, Assert.IsType<SelectionSnapshot>(call).EventArgs);
        else
            Assert.Same(original, call);
        for (var i = 0; i < 100; i++)
        {
            bind(target, null!);
            bind(target, i % 2 == 0 ? first : second);
        }
        first.Calls.Clear();
        var value = new object();
        parameter(target, value);
        second.Enabled = false;
        MouseEvent(target);
        Assert.Empty(second.Calls);
        Assert.Equal(1, second.Checked);
        second.Enabled = true;
        MouseEvent(target);
        Assert.Same(value, Assert.Single(second.Calls));
        Assert.Empty(first.Calls);
        trigger(target, "Click");
        MouseEvent(target);
        trigger(target, " ");
        MouseEvent(target);
        trigger(target, "PreviewMouseUp");
        bind(target, null!);
        MouseEvent(target);
        Assert.Single(second.Calls);
    });

    /// <summary>The label keeps PreviewMouseUp as its default trigger.</summary>
    [Fact]
    public Task LabelUsesDefaultMouseTrigger() => Run(() =>
    {
        var label = new DreamineLabel();
        var command = new Recorder();
        DreamineLabel.SetCommand(label, command);
        Assert.Equal("PreviewMouseUp", DreamineLabel.GetCommandTriggerName(label));
        var mouse = MouseEvent(label);
        Assert.Same(mouse, Assert.Single(command.Calls));
    });

    /// <summary>Command replacement while unloaded takes effect on the next load, and only once.</summary>
    [Fact]
    public Task RebindingWhileSuspendedDoesNotReconnectTheDropDown() => Run(() =>
    {
        var first = new Recorder();
        var second = new Recorder();
        var combo = new TestCombo();
        DreamineComboBox.SetCommandTriggerName(combo, "DropDownClosed");
        DreamineComboBox.SetCommand(combo, first);
        combo.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        DreamineComboBox.SetCommand(combo, second);
        combo.NotifyClosed();
        Assert.Empty(first.Calls);
        Assert.Empty(second.Calls);
        combo.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        combo.NotifyClosed();
        Assert.Single(second.Calls);
    });

    private static (UIElement Target, Action<DependencyObject, string> Trigger,
        Action<DependencyObject, ICommand> Bind, Action<DependencyObject, object> Parameter)
        Input(string kind) => kind switch
    {
        "list" => (new DreamineListBox(), DreamineListBox.SetCommandTriggerName,
            DreamineListBox.SetCommand, DreamineListBox.SetCommandParameter),
        "radio" => (new DreamineRadioButton(), DreamineRadioButton.SetCommandTriggerName,
            DreamineRadioButton.SetCommand, DreamineRadioButton.SetCommandParameter),
        "caption" => (new DreamineTextBlock(), DreamineTextBlock.SetCommandTriggerName,
            DreamineTextBlock.SetCommand, DreamineTextBlock.SetCommandParameter),
        "editor" => (new DreamineTextBox(), DreamineTextBox.SetCommandTriggerName,
            DreamineTextBox.SetCommand, DreamineTextBox.SetCommandParameter),
        "check" => (new DreamineCheckBox(), DreamineCheckBox.SetCommandTriggerName,
            DreamineCheckBox.SetCommand, DreamineCheckBox.SetCommandParameter),
        "label" => (new DreamineLabel(), DreamineLabel.SetCommandTriggerName,
            DreamineLabel.SetCommand, DreamineLabel.SetCommandParameter),
        "choice" => (new DreamineComboBox(), DreamineComboBox.SetCommandTriggerName,
            DreamineComboBox.SetCommand, DreamineComboBox.SetCommandParameter),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>Retains a selection snapshot across changes, and honors a bound parameter and CanExecute.</summary>
    [Fact]
    public Task SelectionSnapshotRetainsTheOriginalSelection() => Run(() =>
    {
        var command = new Recorder();
        var combo = new DreamineComboBox { ItemsSource = PaletteItems };
        DreamineComboBox.SetCommandTriggerName(combo, "selectionchanged, DropDownClosed");
        DreamineComboBox.SetCommand(combo, command);
        combo.SelectedIndex = 1;
        var selected = Assert.IsType<SelectionSnapshot>(Assert.Single(command.Calls));
        Assert.Same(combo, selected.ComboBox);
        Assert.Equal("SelectionChanged", selected.EventName);
        Assert.Same(combo, selected.Sender);
        Assert.IsType<SelectionChangedEventArgs>(selected.EventArgs);
        var token = new object();
        DreamineComboBox.SetCommandParameter(combo, token);
        combo.SelectedIndex = 0;
        Assert.Same(token, command.Calls[1]);
        Assert.Equal("blue", selected.SelectedItem);
        Assert.Equal("blue", selected.SelectedValue);
        Assert.Equal(1, selected.SelectedIndex);
        Assert.Contains("blue", selected.ToString());
        command.Enabled = false;
        combo.SelectedIndex = -1;
        Assert.Equal(2, command.Calls.Count);
    });

    /// <summary>Closing a reusable selector must keep working without binding the command again.</summary>
    [Fact]
    public Task DropDownReconnectsOnceAfterEveryLoad() => Run(() =>
    {
        var command = new Recorder();
        var combo = new TestCombo();
        DreamineComboBox.SetCommand(combo, command);
        combo.NotifyClosed();
        Assert.Empty(command.Calls);
        DreamineComboBox.SetCommandTriggerName(combo, "notClosed");
        combo.NotifyClosed();
        Assert.Empty(command.Calls);
        DreamineComboBox.SetCommandTriggerName(combo, "  dropdownCLOSED , ");
        combo.NotifyClosed();
        var context = Assert.IsType<SelectionSnapshot>(Assert.Single(command.Calls));
        Assert.Same(combo, context.ComboBox);
        Assert.Equal("DropDownClosed", context.EventName);
        Assert.Equal(-1, context.SelectedIndex);
        Assert.Same(EventArgs.Empty, context.EventArgs);
        var token = new object();
        DreamineComboBox.SetCommandParameter(combo, token);
        for (var i = 0; i < 100; i++)
        {
            combo.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            combo.NotifyClosed();
            Assert.Equal(i + 1, command.Calls.Count);
            combo.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            combo.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            combo.NotifyClosed();
            Assert.Equal(i + 2, command.Calls.Count);
            Assert.Same(token, command.Calls[^1]);
        }
        command.Enabled = false;
        combo.NotifyClosed();
        DreamineComboBox.SetCommand(combo, null!);
        combo.NotifyClosed();
        Assert.Equal(101, command.Calls.Count);
    });

    /// <summary>Checks attached command behavior with a plain routed event target.</summary>
    [Fact]
    public Task ComboAttachedToNonSelectorSuppliesEmptySelection() => Run(() =>
    {
        var target = new Button();
        var command = new Recorder();
        DreamineComboBox.SetCommandTriggerName(target, "Click");
        DreamineComboBox.SetCommand(target, command);
        target.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var value = Assert.IsType<SelectionSnapshot>(Assert.Single(command.Calls));
        Assert.Equal(-1, value.SelectedIndex);
        Assert.Null(value.ComboBox);
        Assert.Null(value.SelectedItem);
        Assert.Null(value.SelectedValue);
        Assert.Contains("(null)", value.ToString());
    });

    /// <summary>Committing text after rebinding must notify only the current editor command.</summary>
    [Fact]
    public Task TextChangeUsesCurrentCommandAndCurrentEditor() => Run(() =>
    {
        var editor = new DreamineTextBox();
        var first = new Recorder();
        var second = new Recorder();
        DreamineTextBox.SetCommandTriggerName(editor, "TextChanged");
        DreamineTextBox.SetCommand(editor, first);
        editor.Text = "first";
        DreamineTextBox.SetCommand(editor, second);
        editor.Text = "second";
        Assert.IsType<TextChangedEventArgs>(Assert.Single(first.Calls));
        var args = Assert.IsType<TextChangedEventArgs>(Assert.Single(second.Calls));
        Assert.Same(editor, args.OriginalSource);
    });

    /// <summary>A single press and release must preserve binding and issue one key-up command.</summary>
    [Fact]
    public Task EnterChangesCheckStateAndExecutesOnce() => Run(() =>
    {
        var source = new CheckBox { IsChecked = false };
        var check = new DreamineCheckBox();
        check.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(source.IsChecked))
        {
            Source = source, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        var command = new Recorder();
        DreamineCheckBox.SetCommandTriggerName(check, "PreviewKeyUp");
        DreamineCheckBox.SetCommand(check, command);
        using var presentation = WindowSource();
        var down = KeyEvent(check, presentation, Key.Enter, UIElement.PreviewKeyDownEvent);
        KeyEvent(check, presentation, Key.Enter, UIElement.PreviewKeyUpEvent);
        Assert.True(down.Handled);
        Assert.Single(command.Calls);
        Assert.True(check.IsChecked);
        Assert.True(BindingOperations.IsDataBound(check, ToggleButton.IsCheckedProperty));
        Assert.True(source.IsChecked);
        source.IsChecked = false;
        Assert.False(check.IsChecked);
    });

    private static HwndSource WindowSource() => new(new HwndSourceParameters("ControlInput")
    {
        WindowStyle = 0, Width = 2, Height = 2
    });

    private static KeyEventArgs KeyEvent(UIElement target, PresentationSource source, Key key, RoutedEvent input)
    {
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = input };
        target.RaiseEvent(e);
        return e;
    }

    private static MouseButtonEventArgs MouseEvent(UIElement element, RoutedEvent? action = null)
    {
        var e = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = action ?? UIElement.PreviewMouseUpEvent
        };
        element.RaiseEvent(e);
        return e;
    }

    private sealed class TestCombo : DreamineComboBox
    {
        internal void NotifyClosed() => OnDropDownClosed(EventArgs.Empty);
    }

    private sealed class Recorder : ICommand
    {
        internal int Checked { get; private set; }
        internal List<object?> Calls { get; } = new();
        internal bool Enabled { get; set; } = true;
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter)
        {
            Checked++;
            return Enabled;
        }

        public void Execute(object? parameter) => Calls.Add(parameter);
    }
}
