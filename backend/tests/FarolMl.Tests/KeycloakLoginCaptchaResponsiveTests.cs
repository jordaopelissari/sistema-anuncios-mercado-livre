using Xunit;

namespace FarolMl.Tests;

public sealed class KeycloakLoginCaptchaResponsiveTests
{
    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null
            && !File.Exists(Path.Combine(
                directory.FullName, "docker-compose.infra.yml")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        return directory.FullName;
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([RepoRoot(), .. parts]));

    [Fact]
    public void TurnstileUsesCompactBelowItsFlexibleMinimumWidth()
    {
        var script = Read(
            "keycloak", "themes", "mpia", "login", "resources", "js",
            "mpia-turnstile.js");
        Assert.Contains(
            "container.clientWidth < 300 ? \"compact\" : \"flexible\"",
            script);
        Assert.Contains("size: size", script);
        Assert.Contains("window.turnstile.remove(widgetId)", script);
        Assert.Contains(
            "window.addEventListener(\"resize\", onResize)", script);
        Assert.Contains("mpia-turnstile-compact", script);
        Assert.Contains("window.scrollBy", script);
    }

    [Fact]
    public void LoginThemeFitsMobileViewportWithoutClippingCaptcha()
    {
        var css = Read(
            "keycloak", "themes", "mpia", "login", "resources", "css",
            "mpia.css");
        Assert.Contains("min-height: 100dvh", css);
        Assert.Contains("env(safe-area-inset-bottom)", css);
        Assert.Contains(".mpia-turnstile-compact", css);
        Assert.Contains("min-height: 140px", css);
        Assert.Contains("overflow: visible", css);
        Assert.DoesNotContain(
            ".mpia-turnstile {\n  display: flex;\n"
            + "  justify-content: center;\n  margin: 16px 0 4px;\n"
            + "  max-width: 100%;\n  min-height: 65px;\n"
            + "  overflow: hidden;",
            css);
    }
}
