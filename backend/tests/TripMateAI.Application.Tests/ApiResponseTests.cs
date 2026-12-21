using FluentAssertions;
using TripMateAI.Application.Common;

namespace TripMateAI.Application.Tests;

public class ApiResponseTests
{
    [Fact]
    public void Ok_wraps_data()
    {
        var r = ApiResponse<int>.Ok(5);
        r.Success.Should().BeTrue();
        r.Data.Should().Be(5);
        r.Error.Should().BeNull();
    }

    [Fact]
    public void Fail_wraps_error()
    {
        var r = ApiResponse<int>.Fail(new ApiError("x", "boom"));
        r.Success.Should().BeFalse();
        r.Error!.Code.Should().Be("x");
    }

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(21, 10, 3)]
    [InlineData(20, 10, 2)]
    public void Computes_total_pages(int total, int size, int pages)
        => new PagedResult<int>([], 1, size, total).TotalPages.Should().Be(pages);

    [Fact]
    public void DI_registers_without_error()
    {
        var sc = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        TripMateAI.Application.DependencyInjection.AddApplication(sc);
        sc.Should().NotBeNull();
    }
}
