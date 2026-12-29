using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Dreamine.MVVM.Core;
using Dreamine.MVVM.ViewModels;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed partial class ViewLifetimeTests
{
    private static readonly string[] ExpectedDesignHints = { "", "unused" };

    /// <summary>A design preview can load a private view, preserve names, and resolve its view model.</summary>
    [Fact]
    public Task DesignViewUsesHintsWithoutMutatingDeclarations() => Run(() =>
    {
        using var host = Designer();
        var model = new DesignLeafViewModel();
        DMContainer.RegisterSingleton(model);
        host.AutoWireDesignViewModel = true;
        var typeName = typeof(DesignLeaf).FullName!;
        host.ContentTypeList = new() { typeName };
        var leaf = Assert.IsType<DesignLeaf>(Current(host));
        Assert.Same(model, leaf.DataContext);
        host.ContentList = new() { "", "unused" };
        Assert.Equal(ExpectedDesignHints, host.ContentList);
        Assert.Equal(typeName, Assert.Single(host.ContentTypeList));
        Assert.IsType<DesignLeaf>(Current(host));
        host.ContentTypeList = new() { typeof(DesignLeaf).AssemblyQualifiedName! };
        Assert.Same(model, Current(host).DataContext);
        host.AutoWireDesignViewModel = false;
        host.DesignAssemblyHint = typeof(DesignLeaf).Assembly.GetName().Name!;
        host.DesignBaseNamespaceHint = typeof(DesignLeaf).Namespace!;
        host.ContentTypeList = new() { nameof(DesignLeaf) };
        Assert.Null(Assert.IsType<DesignLeaf>(Current(host)).DataContext);
    });

    /// <summary>Duplicates in the editor have distinct keys, deterministic fallback views and clamped selection.</summary>
    [Fact]
    public Task DesignSelectionAndDuplicateNamesAreStable() => Run(() =>
    {
        using var host = Designer();
        host.AutoWireDesignViewModel = false;
        host.Items.Add(new DreamineTabHostItem { Content = "ignored", Key = "dup", Type = typeof(DesignLeaf).FullName! });
        host.Items.Add(new DreamineTabHostItem { Content = "Missing.Window", Key = "dup" });
        host.Items.Add(new DreamineTabHostItem { Content = "Popup.Key", Key = "dup", Type = "No.Existing", Popup = true });
        host.Items.Add(new DreamineTabHostItem { Content = " " });
        Assert.IsType<DesignLeaf>(Current(host));
        host.SelectView = 1;
        Pump(host);
        Assert.Equal("[design] dup_2", PlaceholderText(host));
        host.SelectView = 99;
        Pump(host);
        Assert.Equal("[design] dup_3", PlaceholderText(host));
        host.SelectView = -1;
        Pump(host);
        Assert.IsType<DesignLeaf>(Current(host));
        host.Items.Clear();
        Assert.Empty(Assert.IsType<Grid>(host.Content).Children);
        host.ContentList = new() { typeof(string).FullName!, "Demo.Missing" };
        Assert.Equal("[design] String", PlaceholderText(host));
        host.ContentList = new() { typeof(FailingPreview).FullName! };
        Assert.Equal("[design] FailingPreview", PlaceholderText(host));
    });

    private static string PlaceholderText(DreamineTabHost host)
    {
        var border = Assert.IsType<Border>(Current(host).Content);
        return Assert.IsType<TextBlock>(border.Child).Text;
    }

    private static UserControl Current(DreamineTabHost host) =>
        Assert.IsType<UserControl>(Assert.Single(Assert.IsType<Grid>(host.Content).Children.Cast<UIElement>()), exactMatch: false);

    private static DreamineTabHost Designer()
    {
        var result = new DreamineTabHost();
        DesignerProperties.SetIsInDesignMode(result, true);
        return result;
    }

    private static void Pump(DispatcherObject target) =>
        target.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    /// <summary>Reloading a control must preserve the menu of an existing tab and not duplicate handlers.</summary>
    [Fact]
    public Task ReloadKeepsOneTabMenu() => Run(() =>
    {
        var tabs = LoadedTabs();
        tabs.AddTab("first", new TextBlock { Text = "one" });
        var tab = Assert.IsType<VsTabItem>(tabs.SelectedItem);
        var menu = Assert.IsType<ContextMenu>(tab.ContextMenu);
        for (var i = 0; i < 100; ++i)
        {
            tabs.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            tabs.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        }
        Assert.Same(menu, tab.ContextMenu);
        Assert.Equal(2, menu.Items.Count);
        tabs.AddTab("second", new Border());
        var next = Assert.IsType<VsTabItem>(tabs.SelectedItem);
        MenuEntry(next, 1).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Same(tab, Assert.Single(tabs.Items.Cast<TabItem>()));
        tabs.RemoveTab(tab);
        Assert.Empty(tabs.Items);
    });

    /// <summary>Keyboard and menu requests obey the closable flag, while an owner can remove a tab explicitly.</summary>
    [Fact]
    public Task ProtectedTabRejectsUserClose() => Run(() =>
    {
        var tabs = LoadedTabs();
        tabs.AddTab("fixed", new Border(), isClosable: false);
        var tab = Assert.IsType<VsTabItem>(tabs.SelectedItem);
        var close = MenuEntry(tab, 1);
        Assert.False(close.IsEnabled);
        close.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.False(tabs.CloseTabCommand.CanExecute(tab));
        tabs.CloseTabCommand.Execute(tab);
        Assert.Same(tab, Assert.Single(tabs.Items.Cast<TabItem>()));
        tab.IsClosable = true;
        Assert.True(close.IsEnabled);
        Assert.True(tabs.CloseTabCommand.CanExecute(tab));
        tabs.CloseTabCommand.Execute(tab);
        Assert.Empty(tabs.Items);
        tabs.AddTab("fixed", new Border(), isClosable: false);
        tabs.RemoveTab(Assert.IsType<VsTabItem>(tabs.SelectedItem));
        Assert.Empty(tabs.Items);
    });

    /// <summary>Moving a tab out and back transfers one logical owner while retaining its content and options.</summary>
    [Fact]
    public Task DetachedWindowCanReturnItsContentToTheTab() => Run(() =>
    {
        var tabs = LoadedTabs();
        var content = new TextBox { Text = "draft" };
        tabs.AddTab("Draft", content);
        var tab = Assert.IsType<VsTabItem>(tabs.SelectedItem);
        tabs.AddTab("Other", new TextBlock());
        MenuEntry(tab, 0).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var floating = Assert.Single(Application.Current.Windows.Cast<Window>(), w => w.Title == "Draft");
        floating.Hide();
        Assert.Same(content, floating.Content);
        Assert.Single(tabs.Items.Cast<TabItem>());
        floating.Close();
        Assert.Equal(2, tabs.Items.Count);
        var restored = Assert.IsType<VsTabItem>(tabs.SelectedItem);
        Assert.NotSame(tab, restored);
        Assert.Equal("Draft", restored.Header);
        Assert.Equal(tab.IsClosable, restored.IsClosable);
        Assert.Same(content, restored.Content);
        Assert.Equal("draft", content.Text);
        Assert.Null(floating.Content);
        Assert.Null(tab.Content);
    });

    /// <summary>Attaching a control must not overwrite a menu provided by its consumer.</summary>
    [Fact]
    public Task PreconfiguredTabMenuIsPreserved() => Run(() =>
    {
        var tabs = new DreamineTabControl();
        var menu = new ContextMenu();
        var item = new VsTabItem { Header = "custom", Content = new Border(), ContextMenu = menu };
        tabs.Items.Add(item);
        tabs.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Assert.Same(menu, item.ContextMenu);
    });

    private static DreamineTabControl LoadedTabs()
    {
        var tabs = new DreamineTabControl();
        tabs.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        return tabs;
    }

    private static MenuItem MenuEntry(VsTabItem tab, int i) => Assert.IsType<MenuItem>(tab.ContextMenu.Items[i]);
}

internal sealed class DesignLeaf : UserControl
{
    private DesignLeaf() { }
}
internal sealed class DesignLeafViewModel : ViewModelBase { }
internal sealed class FailingPreview : UserControl
{
    public FailingPreview() => throw new InvalidOperationException("design fallback");
}
