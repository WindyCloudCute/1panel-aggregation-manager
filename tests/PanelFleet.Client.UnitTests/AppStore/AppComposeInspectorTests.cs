using PanelFleet.Application.AppStore;

namespace PanelFleet.Client.UnitTests.AppStore;

public sealed class AppComposeInspectorTests {
    [Fact]
    public void Compare_IgnoresImageValuesAndMappingKeyOrder() {
        var template = """
            services:
              web:
                image: template/web:1
                environment:
                  A: "1"
                  B: "2"
                ports:
                  - "80:80"
              db:
                image: mysql:8
            """;
        var current = """
            services:
              db:
                image: mirror/mysql:8-patch
              web:
                ports:
                  - '80:80'
                environment:
                  B: "2"
                  A: "1"
                image: locally-built/web:dev
            """;

        Assert.Equal(AppComposeStatus.MatchesTemplate, AppComposeInspector.Compare(current, template));
    }

    [Fact]
    public void Compare_ReportsCustomized_WhenAnyNonImageValueChanges() {
        var template = """
            services:
              web:
                image: template/web:1
                environment:
                  APP_MODE: standard
            """;
        var current = """
            services:
              web:
                image: template/web:1
                environment:
                  APP_MODE: custom
            """;

        Assert.Equal(AppComposeStatus.Customized, AppComposeInspector.Compare(current, template));
    }

    [Fact]
    public void Compare_ReportsCustomized_WhenTopLevelOrServiceListDiffers() {
        var template = "services:\n  web:\n    image: a\n    ports:\n      - '80:80'\n";
        Assert.Equal(
            AppComposeStatus.Customized,
            AppComposeInspector.Compare("name: fork\nservices:\n  web:\n    image: a\n", template));
        Assert.Equal(
            AppComposeStatus.Customized,
            AppComposeInspector.Compare("services:\n  web:\n    ports:\n      - '81:81'\n      - '80:80'\n", template));
    }

    [Fact]
    public void Compare_TreatsMissingOrEmptyComposeAsUnsafe() {
        const string template = "services:\n  web:\n    image: a\n";

        Assert.Equal(AppComposeStatus.Customized, AppComposeInspector.Compare("", template));
        Assert.Equal(AppComposeStatus.Customized, AppComposeInspector.Compare(null, template));
        Assert.Equal(AppComposeStatus.Unavailable, AppComposeInspector.Compare("services:\n  web:\n    image: a\n", ""));
        Assert.Equal(AppComposeStatus.Unavailable, AppComposeInspector.Compare("services:\n  web:\n    image: a\n", null));
    }

    [Theory]
    [InlineData("services: [unclosed")]
    [InlineData("- not-a-mapping")]
    [InlineData("a: 1\n---\nb: 2")]
    public void Compare_TreatsInvalidYamlAsUnavailable(string current) {
        Assert.Equal(
            AppComposeStatus.Unavailable,
            AppComposeInspector.Compare(current, "services:\n  web:\n    image: a\n"));
    }
}
