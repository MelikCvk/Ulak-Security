using IdentityMail.Web.Helpers;
using Xunit;

namespace IdentityMail.Web.Tests;

public class HtmlContentUtilsTests
{
    [Fact]
    public void RemovesScriptElementsFromMessageBody()
    {
        var sanitized = HtmlContentUtils.SanitizeMessageBody("<script>alert('xss')</script><p>hello</p>");

        Assert.DoesNotContain("<script", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<p>hello</p>", sanitized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RemovesJavascriptUrlsFromLinks()
    {
        var sanitized = HtmlContentUtils.SanitizeMessageBody("<a href=\"javascript:alert(1)\">click</a>");

        Assert.DoesNotContain("javascript:", sanitized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RemovesImageTagsAndEventHandlers()
    {
        var sanitized = HtmlContentUtils.SanitizeMessageBody("<img src=x onerror=alert(1)><p onclick=alert(1)>safe</p>");

        Assert.DoesNotContain("<img", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onerror", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", sanitized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StripTags_RemovesMarkupButKeepsText()
    {
        var result = HtmlContentUtils.StripTags("<p>Hello <strong>Ulak</strong></p><script>alert('xss')</script>");

        Assert.DoesNotContain("<p>", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<strong>", result, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Hello", result);
        Assert.Contains("Ulak", result);
        Assert.DoesNotContain("alert", result, StringComparison.OrdinalIgnoreCase);
    }
}
