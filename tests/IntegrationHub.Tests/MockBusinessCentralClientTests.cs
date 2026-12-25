using IntegrationHub.Core.BusinessCentral;

namespace IntegrationHub.Tests;

public sealed class MockBusinessCentralClientTests
{
    [Fact]
    public async Task Item_pages_are_sorted_complete_and_non_overlapping()
    {
        var client = new MockBusinessCentralClient();
        var ct = TestContext.Current.CancellationToken;

        var pages = await client.ListItemPagesAsync(3, ct).ToListAsync(ct);
        var allItems = pages.SelectMany(page => page).ToList();

        Assert.Equal(7, await client.CountItemsAsync(ct));
        Assert.Equal(new[] { 3, 3, 1 }, pages.Select(page => page.Count));
        Assert.Equal(7, allItems.Select(item => item.Number).Distinct().Count());
        Assert.Equal(
            allItems.Select(item => item.Number).OrderBy(number => number, StringComparer.Ordinal),
            allItems.Select(item => item.Number));
    }

    [Fact]
    public async Task Item_page_size_is_clamped_to_at_least_one()
    {
        var client = new MockBusinessCentralClient();
        var ct = TestContext.Current.CancellationToken;

        var pages = await client.ListItemPagesAsync(0, ct).ToListAsync(ct);

        Assert.Equal(7, pages.Count);
        Assert.All(pages, page => Assert.Single(page));
    }
}
