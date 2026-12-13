using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using TInterestAPI.Filters;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class AvatarRequestSizeLimitFilterTests
{
    [Fact]
    public async Task Filter_RejectsOversizedRequestBeforeModelBinding()
    {
        var filter = new AvatarRequestSizeLimitFilter(CreateConfiguration(50));
        var httpContext = new DefaultHttpContext();
        httpContext.Request.ContentLength = 51;
        var context = CreateContext(httpContext);
        var nextCalled = false;

        await filter.OnResourceExecutionAsync(
            context,
            () =>
            {
                nextCalled = true;
                return Task.FromResult(
                    new ResourceExecutedContext(context, Array.Empty<IFilterMetadata>()));
            });

        var result = Assert.IsType<StatusCodeResult>(context.Result);
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, result.StatusCode);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task Filter_AllowsRequestWithinConfiguredLimit()
    {
        var filter = new AvatarRequestSizeLimitFilter(CreateConfiguration(50));
        var httpContext = new DefaultHttpContext();
        httpContext.Request.ContentLength = 50;
        var context = CreateContext(httpContext);
        var nextCalled = false;

        await filter.OnResourceExecutionAsync(
            context,
            () =>
            {
                nextCalled = true;
                return Task.FromResult(
                    new ResourceExecutedContext(context, Array.Empty<IFilterMetadata>()));
            });

        Assert.True(nextCalled);
        Assert.Null(context.Result);
    }

    private static IConfiguration CreateConfiguration(long maxBytes)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Uploads:MaxAvatarRequestBytes"] = maxBytes.ToString()
            })
            .Build();

    private static ResourceExecutingContext CreateContext(HttpContext httpContext)
        => new(
            new ActionContext(httpContext, new Microsoft.AspNetCore.Routing.RouteData(), new ControllerActionDescriptor()),
            Array.Empty<IFilterMetadata>(),
            Array.Empty<IValueProviderFactory>());
}
