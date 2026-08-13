using Microsoft.Web.WebView2.Core;

namespace ScheduledOrderHelper.App.Browser;

internal static class NavigationCompletionPolicy
{
    public static bool ShouldWaitForFollowUp(CoreWebView2WebErrorStatus status) =>
        status == CoreWebView2WebErrorStatus.ConnectionAborted;
}
