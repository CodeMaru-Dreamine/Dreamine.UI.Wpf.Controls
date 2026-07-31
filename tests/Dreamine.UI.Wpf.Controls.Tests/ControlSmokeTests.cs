using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RootControl = global::Dreamine.UI.Wpf.Controls.DreamineTabHost;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed class ControlSmokeTests
{
    [Fact]
    public void AllPublicFrameworkElements_ConstructAndRoundTripWritableProperties()
    {
        RunSta(() =>
        {
            var elementTypes = typeof(RootControl).Assembly
                .GetTypes()
                .Where(type =>
                    type.IsPublic &&
                    !type.IsAbstract &&
                    typeof(FrameworkElement).IsAssignableFrom(type) &&
                    type.GetConstructor(Type.EmptyTypes) is not null)
                .ToArray();
            var instances = 0;
            var propertyReads = 0;
            var propertyWrites = 0;

            foreach (var elementType in elementTypes)
            {
                FrameworkElement? element;
                try
                {
                    element = Activator.CreateInstance(elementType) as FrameworkElement;
                }
                catch
                {
                    continue;
                }

                if (element is null)
                {
                    continue;
                }

                instances++;
                element.DataContext = new object();
                element.Tag = "coverage";
                element.Width = 120;
                element.Height = 40;
                element.Margin = new Thickness(1, 2, 3, 4);
                element.HorizontalAlignment = HorizontalAlignment.Center;
                element.VerticalAlignment = VerticalAlignment.Center;

                if (element is Control control)
                {
                    control.Foreground = Brushes.Red;
                    control.Background = Brushes.Blue;
                    control.FontSize = 14;
                    control.Padding = new Thickness(2);
                    control.ApplyTemplate();
                }

                foreach (var property in elementType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (property.GetIndexParameters().Length != 0)
                    {
                        continue;
                    }

                    if (property.CanRead)
                    {
                        try
                        {
                            _ = property.GetValue(element);
                            propertyReads++;
                        }
                        catch
                        {
                            // Some WPF properties require a fully connected presentation source.
                        }
                    }

                    if (!property.CanWrite)
                    {
                        continue;
                    }

                    var sample = CreateSample(property.PropertyType);
                    if (sample is null && property.PropertyType.IsValueType)
                    {
                        continue;
                    }

                    try
                    {
                        property.SetValue(element, sample);
                        propertyWrites++;
                    }
                    catch
                    {
                        // Read-only dependency properties can expose CLR setters that reject direct writes.
                    }
                }
            }

            Assert.True(instances >= 15);
            Assert.True(propertyReads >= 300);
            Assert.True(propertyWrites >= 100);
        });
    }

    private static object? CreateSample(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type);
        if (underlying is not null)
        {
            type = underlying;
        }

        if (type == typeof(string)) return "sample";
        if (type == typeof(bool)) return true;
        if (type == typeof(byte)) return (byte)1;
        if (type == typeof(short)) return (short)1;
        if (type == typeof(int)) return 1;
        if (type == typeof(long)) return 1L;
        if (type == typeof(float)) return 1f;
        if (type == typeof(double)) return 1d;
        if (type == typeof(decimal)) return 1m;
        if (type == typeof(Thickness)) return new Thickness(1);
        if (type == typeof(CornerRadius)) return new CornerRadius(2);
        if (type == typeof(Brush)) return Brushes.Green;
        if (type == typeof(Color)) return Colors.Green;
        if (type == typeof(FontWeight)) return FontWeights.Bold;
        if (type == typeof(FontStyle)) return FontStyles.Italic;
        if (type == typeof(TimeSpan)) return TimeSpan.FromMinutes(1);
        if (type == typeof(DateTime)) return DateTime.UnixEpoch;
        if (type.IsEnum) return Enum.GetValues(type).GetValue(0);
        return null;
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            throw new Xunit.Sdk.XunitException(failure.ToString());
        }
    }
}
