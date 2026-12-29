using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Led = Dreamine.UI.Wpf.Controls.DreamineCheckLedAttach;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed partial class ViewLifetimeTests
{
    private static readonly int[] ClockBoundaryCases = { 0, 3723, 86399, 3599, 3600 };

    /// <summary>Checks the template contract for focus, rollover and formatted hour/minute/second input.</summary>
    [Theory]
    [InlineData("Hour", 3600)]
    [InlineData("Min", 60)]
    [InlineData("Sec", 1)]
    public Task ClockWrapsAtMidnightAndCommitsEditedValues(string field, int step) => Run(() =>
    {
        var clock = CreateSpinner();
        var hour = Part<TextBox>(clock, "HourBox");
        var min = Part<TextBox>(clock, "MinBox");
        var sec = Part<TextBox>(clock, "SecBox");
        Assert.Same(DreamineTimeSpinner.UpCommand, Part<Button>(clock, "UpButton").Command);
        Assert.Same(DreamineTimeSpinner.DownCommand, Part<Button>(clock, "DownButton").Command);
        FocusPart(Part<TextBox>(clock, field + "Box"));
        foreach (var start in ClockBoundaryCases)
        {
            clock.Time = TimeSpan.FromSeconds(start);
            DreamineTimeSpinner.UpCommand.Execute(null, clock);
            Assert.Equal(TimeSpan.FromSeconds((start + step) % 86400), clock.Time);
            DreamineTimeSpinner.DownCommand.Execute(null, clock);
            Assert.Equal(TimeSpan.FromSeconds(start), clock.Time);
            DreamineTimeSpinner.DownCommand.Execute(null, clock);
            Assert.Equal(TimeSpan.FromSeconds((start + 86400 - step) % 86400), clock.Time);
        }
        hour.Text = "29";
        min.Text = "-9";
        sec.Text = "not a time";
        using var source = WindowSource();
        var edited = Part<TextBox>(clock, field + "Box");
        KeyEvent(edited, source, Key.Enter, UIElement.PreviewKeyDownEvent);
        Assert.Equal(new TimeSpan(23, 0, 0), clock.Time);
        Assert.Equal("23", hour.Text);
        Assert.Equal("00", min.Text);
        Assert.Equal("00", sec.Text);
        sec.Text = "73";
        edited.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.Equal(new TimeSpan(23, 0, 59), clock.Time);
    });

    /// <summary>Detached editor parts must not change the active unit of the replacement template.</summary>
    [Fact]
    public Task ReplacingClockTemplateDisconnectsOldInputs() => Run(() =>
    {
        var clock = CreateSpinner();
        var previous = Part<TextBox>(clock, "HourBox");
        clock.Template = ClockTemplate();
        Assert.True(clock.ApplyTemplate());
        FocusPart(Part<TextBox>(clock, "MinBox"));
        FocusPart(previous);
        DreamineTimeSpinner.UpCommand.Execute(null, clock);
        Assert.Equal(TimeSpan.FromMinutes(1), clock.Time);
    });

    /// <summary>Clock button edits must keep the original binding and respect subsequent model updates.</summary>
    [Fact]
    public Task ClockEditsPreserveExistingBinding() => Run(() =>
    {
        var source = new DreamineTimeSpinner { Time = new TimeSpan(1, 15, 0) };
        var target = CreateSpinner();
        target.SetBinding(DreamineTimeSpinner.TimeProperty, new Binding(nameof(source.Time))
        {
            Source = source, Mode = BindingMode.OneWay
        });
        FocusPart(Part<TextBox>(target, "SecBox"));
        DreamineTimeSpinner.UpCommand.Execute(null, target);
        Assert.Equal(new TimeSpan(1, 15, 1), target.Time);
        Assert.True(BindingOperations.IsDataBound(target, DreamineTimeSpinner.TimeProperty));
        source.Time = new TimeSpan(3, 0, 0);
        Assert.Equal(source.Time, target.Time);
        Part<TextBox>(target, "SecBox").Text = "37";
        Part<TextBox>(target, "SecBox").RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.Equal(new TimeSpan(3, 0, 37), target.Time);
        Assert.True(BindingOperations.IsDataBound(target, DreamineTimeSpinner.TimeProperty));
    });

    private static void FocusPart(TextBox box) => box.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent));

    private static ControlTemplate ClockTemplate() => TemplateFor(typeof(DreamineTimeSpinner),
        (typeof(TextBox), "HourBox"), (typeof(TextBox), "MinBox"), (typeof(TextBox), "SecBox"),
        (typeof(Button), "UpButton"), (typeof(Button), "DownButton"));

    private static DreamineTimeSpinner CreateSpinner()
    {
        var spinner = new DreamineTimeSpinner { Template = ClockTemplate() };
        Assert.True(spinner.ApplyTemplate());
        return spinner;
    }

    private static ControlTemplate TemplateFor(Type type, params (Type Kind, string Name)[] parts)
    {
        var panel = new FrameworkElementFactory(typeof(StackPanel));
        foreach (var part in parts)
            panel.AppendChild(new FrameworkElementFactory(part.Kind, "PART_" + part.Name));
        return new ControlTemplate(type) { VisualTree = panel };
    }

    private static T Part<T>(Control host, string name) where T : FrameworkElement =>
        Assert.IsType<T>(host.Template.FindName("PART_" + name, host));

    /// <summary>Checks the host and input control synchronize in both directions across template changes.</summary>
    [Fact]
    public Task PasswordTemplateUpdatesBoundValueWithoutFeedback() => Run(() =>
    {
        var model = new TextBox { Text = "sample" };
        var host = new DreaminePasswordBox();
        host.SetBinding(DreaminePasswordBox.PasswordProperty, new Binding(nameof(TextBox.Text))
        {
            Source = model, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        var box = AttachPasswordPart(host);
        Assert.Equal(model.Text, box.Password);
        Assert.False(host.IsPasswordEmpty);
        box.Password = string.Empty;
        Assert.True(host.IsPasswordEmpty);
        Assert.Empty(model.Text);
        var next = AttachPasswordPart(host);
        model.Text = "second";
        Assert.Equal(model.Text, next.Password);
        Assert.Empty(box.Password);
        box.Password = "stale";
        Assert.Equal("second", host.Password);
        next.Password = "third";
        Assert.Equal("third", model.Text);
        Assert.True(BindingOperations.IsDataBound(host, DreaminePasswordBox.PasswordProperty));
    });

    private static PasswordBox AttachPasswordPart(DreaminePasswordBox host)
    {
        host.Template = TemplateFor(typeof(DreaminePasswordBox), (typeof(PasswordBox), "PasswordBox"));
        Assert.True(host.ApplyTemplate());
        return Part<PasswordBox>(host, "PasswordBox");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (PasswordBox OldPart, WeakReference Host) RetainOnlyTheOldEditor()
    {
        var host = new DreaminePasswordBox();
        var part = AttachPasswordPart(host);
        AttachPasswordPart(host);
        Assert.Null(part.TemplatedParent);
        return (part, new WeakReference(host));
    }

    /// <summary>Holding a detached editor must not keep the replacement password host alive.</summary>
    [Fact]
    public Task RetiredPasswordPartDoesNotOwnItsHost() => Run(() =>
    {
        var (old, host) = RetainOnlyTheOldEditor();
        Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), DispatcherPriority.ApplicationIdle);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(host.IsAlive);
        GC.KeepAlive(old);
    });

    /// <summary>Measures and renders the same glass and filament under decimal point and comma locales.</summary>
    [Fact]
    public Task BulbRendersAcrossCulturesAndShowsItsState() => Run(() =>
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var off = BulbPixels(false);
            var on = BulbPixels(true);
            Assert.False(on.SequenceEqual(off));
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(on, BulbPixels(true));
        }
        finally { CultureInfo.CurrentCulture = culture; }
    });

    private static byte[] BulbPixels(bool on)
    {
        var bulb = new DreamineLightBulb { Diameter = 20, IsOn = on };
        bulb.Measure(new Size(80, 80));
        Assert.Equal(40d, bulb.DesiredSize.Width);
        bulb.Arrange(new Rect(0, 0, 80, 80));
        var bitmap = new RenderTargetBitmap(80, 80, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(bulb);
        var pixels = new byte[80 * 80 * 4];
        bitmap.CopyPixels(pixels, 320, 0);
        return pixels;
    }

    /// <summary>Creates and releases the adorner and verifies the live property bindings.</summary>
    [Fact]
    public Task CheckLedFollowsOneAdornerThroughReloads() => Run(() =>
    {
        var target = new Border { Width = 94, Height = 32 };
        Led.SetIsEnabled(target, true);
        var parent = new AdornerDecorator { Child = target };
        parent.Measure(new Size(150, 60));
        parent.Arrange(new Rect(0, 0, 150, 60));
        target.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        var layer = parent.AdornerLayer;
        var adorner = Assert.Single(layer.GetAdorners(target)!);
        var led = Assert.IsType<DreamineCheckLed>(VisualTreeHelper.GetChild(adorner, 0));
        Led.SetIsOn(target, true);
        Led.SetIsPulse(target, true);
        Led.SetDiameter(target, 16);
        Led.SetMargin(target, 4);
        Led.SetInnerScale(target, .6);
        Led.SetOnInnerFill(target, Brushes.Orange);
        Led.SetOnOuterFill(target, Brushes.Red);
        Led.SetOffInnerFill(target, Brushes.Silver);
        Led.SetOffOuterFill(target, Brushes.Gray);
        Led.SetStrokeBrush(target, Brushes.Black);
        Led.SetStrokeThickness(target, 3);
        Assert.True(led.IsOn && led.IsPulse);
        Assert.Equal(Led.GetDiameter(target), led.Diameter);
        Assert.Equal(Led.GetMargin(target), led.EdgeOffset);
        Assert.Equal(Led.GetInnerScale(target), led.InnerScale);
        Assert.Equal(Led.GetStrokeThickness(target), led.StrokeThickness);
        Assert.Same(Led.GetStrokeBrush(target), led.StrokeBrush);
        Assert.Same(Led.GetOnInnerFill(target), led.OnInnerFill);
        Assert.Same(Led.GetOnOuterFill(target), led.OnOuterFill);
        Assert.Same(Led.GetOffInnerFill(target), led.OffInnerFill);
        Assert.Same(Led.GetOffOuterFill(target), led.OffOuterFill);
        Assert.False(led.IsHitTestVisible);
        Assert.Same(adorner, Assert.Single(layer.GetAdorners(target)!));
        target.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        Assert.Null(layer.GetAdorners(target));
        target.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Assert.NotSame(adorner, Assert.Single(layer.GetAdorners(target)!));
        Led.SetIsEnabled(target, false);
        Assert.Null(layer.GetAdorners(target));
    });

    /// <summary>Expanding and clicking an image both honor command authorization.</summary>
    [Fact]
    public Task ExpanderAndImageRespectDisabledCommands() => Run(() =>
    {
        var command = new Recorder { Enabled = false };
        var expander = new DreamineExpander { ExpandChangedCommand = command, ShowExpandIcon = false };
        expander.IsExpanded = false;
        Assert.True(expander.IsExpanded);
        var image = new DreamineImage { ClickCommand = command, CommandParameter = "photo" };
        MouseEvent(image, UIElement.MouseLeftButtonUpEvent);
        Assert.Empty(command.Calls);
        command.Enabled = true;
        expander.IsExpanded = false;
        Assert.False(expander.IsExpanded);
        Assert.Null(Assert.Single(command.Calls));
        MouseEvent(image, UIElement.MouseLeftButtonUpEvent);
        Assert.Equal("photo", command.Calls[1]);
    });
}
