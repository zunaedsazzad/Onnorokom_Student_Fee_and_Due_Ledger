using FeeLedger.Application.Common.Paging;

namespace FeeLedger.UnitTests.Application;

public class PagingTests
{
    [Fact]
    public void Defaults_to_first_page_of_twenty()
    {
        var page = new PageRequest();

        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.Size);
        Assert.Equal(0, page.Skip);
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, 500, 1, 100)]
    [InlineData(3, 10, 3, 10)]
    public void Clamps_out_of_range_values(int page, int size, int expectedPage, int expectedSize)
    {
        var request = new PageRequest(page, size);

        Assert.Equal(expectedPage, request.Page);
        Assert.Equal(expectedSize, request.Size);
    }

    [Fact]
    public void Skip_is_zero_based()
    {
        Assert.Equal(40, new PageRequest(3, 20).Skip);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(20, 1)]
    [InlineData(21, 2)]
    public void Total_pages_rounds_up(long totalItems, int expectedPages)
    {
        Assert.Equal(expectedPages, new PagedResult<int>([], 1, 20, totalItems).TotalPages);
    }
}
