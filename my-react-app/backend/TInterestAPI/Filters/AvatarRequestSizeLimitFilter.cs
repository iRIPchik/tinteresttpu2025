using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TInterestAPI.Filters;

public sealed class AvatarRequestSizeLimitFilter(IConfiguration configuration) : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(
        ResourceExecutingContext context,
        ResourceExecutionDelegate next)
    {
        var maxBytes = configuration.GetValue(
            "Uploads:MaxAvatarRequestBytes",
            204L * 1024 * 1024);
        if (maxBytes <= 0)
            throw new InvalidOperationException("Uploads:MaxAvatarRequestBytes must be positive.");

        var request = context.HttpContext.Request;
        if (request.ContentLength is > 0 && request.ContentLength > maxBytes)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
            return;
        }

        var bodySizeFeature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodySizeFeature is null || bodySizeFeature.IsReadOnly)
        {
            if (request.ContentLength is null)
            {
                context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
                return;
            }
        }
        else
        {
            bodySizeFeature.MaxRequestBodySize = maxBytes;
        }

        await next();
    }
}
