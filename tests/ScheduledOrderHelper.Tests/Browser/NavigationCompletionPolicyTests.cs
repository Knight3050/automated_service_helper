using Microsoft.Web.WebView2.Core;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class NavigationCompletionPolicyTests
{
    [Fact]
    public void ConnectionAborted_WaitsForFollowUpNavigation()
    {
        Assert.True(NavigationCompletionPolicy.ShouldWaitForFollowUp(
            CoreWebView2WebErrorStatus.ConnectionAborted));
    }

    [Fact]
    public void NameNotResolved_DoesNotWaitForFollowUpNavigation()
    {
        Assert.False(NavigationCompletionPolicy.ShouldWaitForFollowUp(
            CoreWebView2WebErrorStatus.HostNameNotResolved));
    }
}
