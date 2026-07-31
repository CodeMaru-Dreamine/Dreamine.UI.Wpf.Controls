using Dreamine.UI.Wpf.Controls.ViewRegion;

namespace Dreamine.UI.Wpf.Controls.Tests;

public sealed class ViewModelKeyCacheTests
{
    [Fact]
    public void GetOrIncrementStartsAtOneForNewTypeName()
    {
        ViewModelKeyCache.Reset();

        var actual = ViewModelKeyCache.GetOrIncrement("MainViewModel");

        Assert.Equal(1, actual);
        Assert.Equal(1, ViewModelKeyCache.IndexMap["MainViewModel"]);
    }

    [Fact]
    public void GetOrIncrementTracksSeparateTypeNames()
    {
        ViewModelKeyCache.Reset();

        ViewModelKeyCache.GetOrIncrement("MainViewModel");
        ViewModelKeyCache.GetOrIncrement("MainViewModel");
        var detailsIndex = ViewModelKeyCache.GetOrIncrement("DetailsViewModel");

        Assert.Equal(2, ViewModelKeyCache.IndexMap["MainViewModel"]);
        Assert.Equal(1, detailsIndex);
    }

    [Fact]
    public void ResetClearsStoredIndexes()
    {
        ViewModelKeyCache.GetOrIncrement("MainViewModel");

        ViewModelKeyCache.Reset();

        Assert.Empty(ViewModelKeyCache.IndexMap);
    }

    [Fact]
    public void GetOrIncrementRejectsNullAndOverflow()
    {
        ViewModelKeyCache.Reset();

        Assert.Throws<ArgumentNullException>(() => ViewModelKeyCache.GetOrIncrement(null!));

        ViewModelKeyCache.IndexMap["OverflowViewModel"] = long.MaxValue;
        Assert.Throws<OverflowException>(
            () => ViewModelKeyCache.GetOrIncrement("OverflowViewModel"));
    }
}
