using IntegrationHub.Core.BusinessCentral;

namespace IntegrationHub.Tests;

public sealed class MockBusinessCentralClientTests
{
    [Fact]
    public async Task Item_pages_are_sorted_complete_and_non_overlapping()
    {
        var client = new MockBusinessCentralClient();
        var ct = TestContext.Current.CancellationToken;

        var firstPage = await client.ListItemsPageAsync(0, 3, ct);
        var secondPage = await client.ListItemsPageAsync(3, 3, ct);
        var thirdPage = await client.ListItemsPageAsync(6, 3, ct);
        var allItems = firstPage.Concat(secondPage).Concat(thirdPage).ToList();

        Assert.Equal(7, await client.CountItemsAsync(ct));
        Assert.Equal(new[] { 3, 3, 1 }, new[] { firstPage.Count, secondPage.Count, thirdPage.Count });
        Assert.Equal(7, allItems.Select(item => item.Number).Distinct().Count());
        Assert.Equal(
            allItems.Select(item => item.Number).OrderBy(number => number, StringComparer.Ordinal),
            allItems.Select(item => item.Number));
    }

    [Fact]
    public async Task Negative_skip_is_rejected()
    {
        var client = new MockBusinessCentralClient();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await client.ListItemsPageAsync(-1, 3, ct));
    }
}
