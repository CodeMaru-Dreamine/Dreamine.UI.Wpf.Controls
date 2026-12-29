using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed partial class ViewLifetimeTests
{
    /// <summary>Command parameters take precedence over standard button parameters and then routed events.</summary>
    [Fact]
    public Task DeferredButtonRespectsParametersAndFilters() => Run(() =>
    {
        var command = new Recorder();
        var button = new DreamineButton { Command = command };
        Assert.Equal("PreviewMouseUp", DreamineButton.GetCommandTriggerName(button));
        var first = MouseEvent(button);
        Pump(button);
        Assert.True(first.Handled);
        Assert.Same(first, Assert.Single(command.Calls));
        ((ButtonBase)button).CommandParameter = "native";
        DreamineButton.SetCommandTriggerName(button, "  MouseDoubleClick, PreviewKeyUp, CLIck ");
        MouseEvent(button);
        MouseEvent(button, Control.MouseDoubleClickEvent);
        Pump(button);
        Assert.Equal("native", command.Calls[1]);
        var attached = new object();
        DreamineButton.SetCommandParameter(button, attached);
        var click = new RoutedEventArgs(ButtonBase.ClickEvent);
        button.RaiseEvent(click);
        Pump(button);
        Assert.Same(attached, command.Calls[2]);
        Assert.True(click.Handled);
        using var source = WindowSource();
        KeyEvent(button, source, Key.Enter, UIElement.PreviewKeyUpEvent);
        Pump(button);
        Assert.Same(attached, command.Calls[3]);
        command.Enabled = false;
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pump(button);
        command.Enabled = true;
        DreamineButton.SetCommandTriggerName(button, " ");
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pump(button);
        Assert.Equal(4, command.Calls.Count);
    });

    /// <summary>WPF and the attached command cannot execute the same command twice.</summary>
    [Fact]
    public Task RoutedClickWithANativeCommandExecutesOnce() => Run(() =>
    {
        var command = new Recorder();
        var native = new NativeButton { Command = command, CommandParameter = "once" };
        DreamineButton.SetCommandTriggerName(native, "Click");
        DreamineButton.SetCommand(native, command);
        native.InvokeClick();
        Pump(native);
        Assert.Equal("once", Assert.Single(command.Calls));
    });

    private sealed class NativeButton : Button
    {
        internal void InvokeClick() => OnClick();
    }

    /// <summary>A dispatcher continuation must not deliver a previous row's input to its replacement.</summary>
    [Fact]
    public Task PendingInputMustNotInvokeTheNextRowsCommand() => Run(() =>
    {
        var previous = new Recorder();
        var current = new Recorder();
        var button = new DreamineButton { Command = previous };
        MouseEvent(button);
        button.Command = current;
        Pump(button);
        Assert.Empty(current.Calls);
        var next = MouseEvent(button);
        Pump(button);
        Assert.Same(next, Assert.Single(current.Calls));
    });

    /// <summary>A virtualized row may reuse a command while its context is already different.</summary>
    [Fact]
    public Task PendingInputMustNotUseARecycledDataContext() => Run(() =>
    {
        var command = new Recorder();
        var button = new DreamineButton { Command = command, DataContext = new object() };
        DreamineButton.SetCommandParameter(button, "previous");
        MouseEvent(button);
        button.DataContext = new object();
        DreamineButton.SetCommandParameter(button, "next");
        Pump(button);
        Assert.Empty(command.Calls);
        MouseEvent(button);
        Pump(button);
        Assert.Equal("next", Assert.Single(command.Calls));
    });

    /// <summary>Empty comma-separated tokens are not a wildcard.</summary>
    [Fact]
    public Task ButtonWithNoUsableTriggerIgnoresInput() => Run(() =>
    {
        var command = new Recorder();
        var button = new DreamineButton { Command = command };
        DreamineButton.SetCommandTriggerName(button, " , , ");
        MouseEvent(button);
        Pump(button);
        Assert.Empty(command.Calls);
    });

    /// <summary>Shadow settings apply to the active template and stop updating the retired one.</summary>
    [Fact]
    public Task ButtonShadowFollowsTheCurrentTemplate() => Run(() =>
    {
        var button = new DreamineButton
        {
            Template = ShadowTemplate(), UseShadow = true, ShadowDepth = 4, ShadowOpacity = .55,
            ShadowBlurRadius = 12, ShadowDirection = 135, ShadowColor = Colors.Navy
        };
        Assert.True(button.ApplyTemplate());
        var host = Assert.IsType<Border>(button.Template.FindName("ShadowHost", button));
        var shadow = Assert.IsType<DropShadowEffect>(host.Effect);
        Assert.Equal(12, shadow.BlurRadius);
        Assert.Equal(.55, shadow.Opacity);
        Assert.Equal(4, shadow.ShadowDepth);
        Assert.Equal(135, shadow.Direction);
        Assert.Equal(Colors.Navy, shadow.Color);
        button.Template = ShadowTemplate();
        Assert.True(button.ApplyTemplate());
        var replacement = Assert.IsType<Border>(button.Template.FindName("ShadowHost", button));
        button.UseShadow = false;
        Assert.Null(replacement.Effect);
        Assert.Same(shadow, host.Effect);
        button.UseShadow = true;
        button.ShadowColor = Colors.Maroon;
        Assert.Equal(Colors.Maroon, Assert.IsType<DropShadowEffect>(replacement.Effect).Color);
    });

    private static ControlTemplate ShadowTemplate() => new(typeof(DreamineButton))
    {
        VisualTree = new FrameworkElementFactory(typeof(Border), "ShadowHost")
    };

    /// <summary>Legacy key triggers, mouse double-clicks and clicks use the current parameter only once.</summary>
    [Theory]
    [InlineData("list", true)]
    [InlineData("radio", true)]
    [InlineData("editor", true)]
    [InlineData("choice", false)]
    [InlineData("check", false)]
    public Task RoutedTriggersRunOnce(string kind, bool legacy) => Run(() =>
    {
        var (element, trigger, bind, parameter) = Input(kind);
        var marker = new object();
        var command = new Recorder();
        parameter(element, marker);
        trigger(element, "MouseDoubleClick, Click, PreviewKeyUp");
        bind(element, command);
        MouseEvent(element, Control.MouseDoubleClickEvent);
        Assert.Same(marker, Assert.Single(command.Calls));
        element.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(2, command.Calls.Count);
        using var source = WindowSource();
        KeyEvent(element, source, Key.Space, legacy ? UIElement.PreviewKeyDownEvent : UIElement.PreviewKeyUpEvent);
        Assert.Equal(3, command.Calls.Count);
        Assert.All(command.Calls, value => Assert.Same(marker, value));
    });

    /// <summary>Requesting focus restoration on Enter consumes only a key with a real previous focus.</summary>
    [Fact]
    public Task EditorRestoresPreviousFocusOnEnterOnly() => Run(() =>
    {
        using var source = WindowSource();
        var editor = new DreamineTextBox();
        var panel = new ContentControl
        {
            Content = new Border { Child = new TextBox { Focusable = true } }
        };
        panel.ApplyTemplate();
        Assert.False(KeyEvent(editor, source, Key.Enter, UIElement.PreviewKeyDownEvent).Handled);
        editor.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 1, panel, editor)
        {
            RoutedEvent = Keyboard.GotKeyboardFocusEvent
        });
        Assert.False(KeyEvent(editor, source, Key.F2, UIElement.PreviewKeyDownEvent).Handled);
        Assert.True(KeyEvent(editor, source, Key.Enter, UIElement.PreviewKeyDownEvent).Handled);
        Pump(editor);
    });
}
