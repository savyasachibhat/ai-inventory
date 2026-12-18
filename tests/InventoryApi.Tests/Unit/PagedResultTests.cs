using InventoryApi.Api.Common;
using Xunit;

namespace InventoryApi.Tests.Unit;

public class PagedResultTests
{
    [Theory]
    [InlineData(10, 3, 4)]
    [InlineData(9, 3, 3)]
    [InlineData(0, 3, 0)]
    public void TotalPages_RoundsUpToCoverAllItems(int totalCount, int pageSize, int expectedTotalPages)
    {
        var result = new PagedResult<string>
        {
            Items = [],
            Page = 1,
            PageSize = pageSize,
            TotalCount = totalCount,
        };

        Assert.Equal(expectedTotalPages, result.TotalPages);
    }

    [Fact]
    public void PageSize_AboveMax_IsClampedDownToMax()
    {
        var query = new ProductQueryParameters { PageSize = 500 };

        Assert.Equal(100, query.PageSize);
    }

    [Fact]
    public void PageSize_Zero_IsClampedToMax()
    {
        var query = new ProductQueryParameters { PageSize = 0 };

        Assert.Equal(100, query.PageSize);
    }
}
