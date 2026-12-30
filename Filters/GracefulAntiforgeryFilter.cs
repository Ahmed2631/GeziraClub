using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace GeziraClubDine.Filters;

/// <summary>
/// Converts stale antiforgery token failures (HTTP 400) on browser form submissions
/// into a clean redirect back to the originating page with a friendly notice.
/// </summary>
public sealed class GracefulAntiforgeryFilter : Attribute, IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not IAntiforgeryValidationFailedResult)
            return;

        // Only handle standard HTML form POSTs; keep JSON APIs returning 400
        var accept = context.HttpContext.Request.Headers.Accept.ToString();
        var contentType = context.HttpContext.Request.ContentType ?? string.Empty;
        if (contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
            (!accept.Contains("text/html", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(accept)))
        {
            return;
        }

        var tempDataFactory = context.HttpContext.RequestServices.GetService<ITempDataDictionaryFactory>();
        if (tempDataFactory != null)
        {
            var tempData = tempDataFactory.GetTempData(context.HttpContext);
            tempData["Error"] = "Your page security token refreshed automatically. Please submit the form once more.";
            tempData.Save();
        }

        var referer = context.HttpContext.Request.Headers.Referer.ToString();
        string target = "/admin/admin/club";
        if (Uri.TryCreate(referer, UriKind.Absolute, out var refUri) &&
            string.Equals(refUri.Authority, context.HttpContext.Request.Host.Value, StringComparison.OrdinalIgnoreCase))
        {
            target = refUri.PathAndQuery;
        }
        else if (context.HttpContext.Request.Path.StartsWithSegments("/venue", StringComparison.OrdinalIgnoreCase))
        {
            target = "/venue";
        }
        else if (context.HttpContext.Request.Path.StartsWithSegments("/Account", StringComparison.OrdinalIgnoreCase))
        {
            target = "/Account/Login";
        }

        context.Result = new RedirectResult(target);
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
