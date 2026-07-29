using System.Globalization;
using System.Windows;
using Dreamine.UI.Wpf.Controls.Converters;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed class NullToUnsetConverterTests
{
    [Fact]
    public void ConvertReturnsUnsetValueWhenSourceIsNull()
    {
        var actual = NullToUnsetConverter.Instance.Convert(
            null,
            typeof(object),
            parameter: null,
            CultureInfo.InvariantCulture);

        Assert.Same(DependencyProperty.UnsetValue, actual);
    }

    [Fact]
    public void ConvertReturnsOriginalValueWhenSourceIsNotNull()
    {
        var source = new object();

        var actual = NullToUnsetConverter.Instance.Convert(
            source,
            typeof(object),
            parameter: null,
            CultureInfo.InvariantCulture);

        Assert.Same(source, actual);
    }

    [Fact]
    public void ConvertBackReturnsOriginalValue()
    {
        var source = new object();

        var actual = NullToUnsetConverter.Instance.ConvertBack(
            source,
            typeof(object),
            parameter: null,
            CultureInfo.InvariantCulture);

        Assert.Same(source, actual);
    }
}
