using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NMB_HlabSystem_Backend_.Data;

namespace NMB_HlabSystem_Backend_.Services;

/// <summary>Turns a blocked write to a cancelled request into a normal error message instead of a 500.</summary>
public class InactiveRequestExceptionFilter : IExceptionFilter
{
    private readonly ITempDataDictionaryFactory _tempData;

    public InactiveRequestExceptionFilter(ITempDataDictionaryFactory tempData) => _tempData = tempData;

    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not InactiveRequestException ex) return;

        var http = context.HttpContext;
        if (http.Request.Headers.XRequestedWith == "XMLHttpRequest" || http.Request.Path.StartsWithSegments("/api"))
        {
            context.Result = new JsonResult(new { ok = false, message = ex.Message, tone = "error" });
        }
        else
        {
            _tempData.GetTempData(http)["Error"] = ex.Message;
            var referer = http.Request.Headers.Referer.ToString();
            context.Result = Uri.TryCreate(referer, UriKind.Absolute, out var uri) && uri.Host == http.Request.Host.Host
                ? new RedirectResult(uri.PathAndQuery)
                : new RedirectResult("/");
        }
        context.ExceptionHandled = true;
    }
}
