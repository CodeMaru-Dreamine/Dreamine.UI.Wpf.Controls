using System.Windows;
using System.Windows.Controls;
using Dreamine.MVVM.ViewModels;
using Dreamine.UI.Wpf.Controls.ViewRegion;

namespace Dreamine.UI.Wpf.Controls.Tests
{
    public sealed partial class ViewLifetimeTests
    {
        private static readonly string[] PopupKeys = { "warehouse", "orders" };
        private static readonly string[] HiddenTrace = { "hidden", "deactivate" };

        /// <summary>Closing two open popups must route each visibility callback to its own registered model.</summary>
        [Fact]
        public Task HidesEachOpenPopupUsingItsOwnRegistration() => Run(() =>
        {
            var a = new LifecycleObserver();
            var b = new LifecycleObserver();
            var windows = new Dictionary<string, Window>();
            try
            {
                foreach (var key in PopupKeys)
                {
                    var window = new Window
                    {
                        ShowInTaskbar = false, ShowActivated = false,
                        WindowStyle = WindowStyle.None, Left = -20000, Top = -20000, Width = 2, Height = 2
                    };
                    windows.Add(key, window);
                    window.Show();
                }
                ViewSwitcher.RegisterViewModel("warehouse", a);
                ViewSwitcher.RegisterViewModel("orders", b);
                var home = new Border { Visibility = Visibility.Collapsed };
                var cart = new Border();
                var views = new Dictionary<string, FrameworkElement> { ["home"] = home, ["cart"] = cart };
                var switcher = new ViewSwitcher(windows, views, true);
                Assert.True(switcher.IsPopupName("warehouse"));
                Assert.False(switcher.IsPopupName(null!));
                switcher.Switch("home", true);
                Assert.Empty(a.Calls);
                Assert.Empty(b.Calls);
                switcher.Switch("cart", false);
                Assert.Equal(Visibility.Hidden, home.Visibility);
                Assert.Equal(Visibility.Visible, cart.Visibility);
                Assert.All(windows.Values, window => Assert.False(window.IsVisible));
                Assert.Equal(HiddenTrace, a.Calls);
                Assert.Equal(a.Calls.ToArray(), b.Calls.ToArray());
            }
            finally
            {
                ViewSwitcher.UnregisterViewModel("warehouse", a);
                ViewSwitcher.UnregisterViewModel("orders", b);
                foreach (var window in windows.Values) window.Close();
            }
        });

        /// <summary>A qualified view name and its matching model must not fall back to an unrelated feature.</summary>
        [Fact]
        public Task QualifiedViewsResolveWithinTheirFeature() => Run(() =>
        {
            CheckPair<Store.Views.InvoiceView, Store.ViewModels.InvoiceViewModel>();
            CheckPair<Ledger.Views.InvoiceView, Ledger.ViewModels.InvoiceViewModel>();
        });

        private static void CheckPair<TView, TModel>() where TView : UserControl
        {
            using var view = ViewLoader.LoadViewWithViewModel(typeof(TView).FullName!, false);
            Assert.IsType<TView>(view.FrameworkView);
            Assert.Equal(typeof(TModel), view.ViewModelType);
            Assert.IsType<TModel>(view.FrameworkView!.DataContext);
        }

        /// <summary>Embedded windows pass the data context, content and view resources to the host.</summary>
        [Fact]
        public Task EmbedsWindowContentAndResources() => Run(() =>
        {
            using var result = ViewLoader.LoadViewWithViewModel(typeof(EmbeddedStockWindow).FullName!, false);
            var host = Assert.IsType<ContentControl>(result.FrameworkView);
            Assert.IsType<EmbeddedStockWindowViewModel>(host.DataContext);
            Assert.IsType<TextBlock>(host.Content);
            Assert.Same(result.View!.DataContext, host.DataContext);
            Assert.Equal("stock", host.Resources["origin"]);
        });

        /// <summary>Missing and non-visual view types render an error without assigning a resource owner.</summary>
        [Fact]
        public Task MissingOrNonVisualTypesDoNotRetainAnOwner() => Run(() =>
        {
            foreach (var name in new[] { "Dreamine.Unknown.NoSuchWindowInThisProcess", typeof(NonVisual).FullName!,
                         typeof(EmptyWindow).FullName! })
            {
                using var result = ViewLoader.LoadViewWithViewModel(name, false);
                Assert.IsType<TextBlock>(result.FrameworkView);
                Assert.Null(result.UniqueKey);
                Assert.Null(result.FrameworkView!.DataContext);
            }
        });
    }

    internal sealed class EmptyWindow : Window { }
    internal sealed class NonVisual { }
    internal sealed class EmbeddedStockWindow : Window
    {
        /// <summary>Provides content and a local resource.</summary>
        public EmbeddedStockWindow()
        {
            Content = new TextBlock();
            Resources.Add("origin", "stock");
        }
    }
    internal sealed class EmbeddedStockWindowViewModel : ViewModelBase { }
}

namespace Dreamine.UI.Wpf.Controls.Tests.Store.Views
{
    internal sealed class InvoiceView : UserControl { }
}

namespace Dreamine.UI.Wpf.Controls.Tests.Store.ViewModels
{
    internal sealed class InvoiceViewModel : ViewModelBase { }
}

namespace Dreamine.UI.Wpf.Controls.Tests.Ledger.Views
{
    internal sealed class InvoiceView : UserControl { }
}

namespace Dreamine.UI.Wpf.Controls.Tests.Ledger.ViewModels
{
    internal sealed class InvoiceViewModel : ViewModelBase { }
}
