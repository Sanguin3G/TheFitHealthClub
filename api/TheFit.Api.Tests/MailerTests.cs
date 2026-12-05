using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Tests;

/// <summary>Resend: what the live site sends through (Railway Hobby blocks SMTP). No real email leaves the test.</summary>
public sealed class MailerTests
{
    [Fact]
    public async Task Report_goes_to_Resend_with_the_key_sender_and_attachment()
    {
        var resend = new FakeResend(HttpStatusCode.OK, """{"id":"abc"}""");
        var mailer = Mailer(resend);

        var (sent, error) = await mailer.SendReportAsync(
            ["owner@example.com", " Owner@Example.com ", ""], "BÃ¡o cÃ¡o thÃ¡ng", "Ná»™i dung", "<p>Ná»™i dung</p>",
            ("bao-cao.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", [1, 2, 3]));

        Assert.True(sent, error);
        Assert.Equal(HttpMethod.Post, resend.Request!.Method);
        Assert.Equal("https://api.resend.com/emails", resend.Request.RequestUri!.ToString());
        Assert.Equal("Bearer re_test_key", resend.Request.Headers.Authorization!.ToString());

        var body = JsonDocument.Parse(resend.Body!).RootElement;
        Assert.Equal("The Fit <lienhe@thefit.com.vn>", body.GetProperty("from").GetString());
        Assert.Equal(["owner@example.com"], body.GetProperty("to").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("BÃ¡o cÃ¡o thÃ¡ng", body.GetProperty("subject").GetString());
        Assert.Equal("<p>Ná»™i dung</p>", body.GetProperty("html").GetString());
        var file = body.GetProperty("attachments")[0];
        Assert.Equal("bao-cao.xlsx", file.GetProperty("filename").GetString());
        Assert.Equal(Convert.ToBase64String([1, 2, 3]), file.GetProperty("content").GetString());
    }

    [Fact]
    public async Task A_refusal_from_Resend_is_explained_not_swallowed()
    {
        var mailer = Mailer(new FakeResend(HttpStatusCode.Forbidden,
            """{"statusCode":403,"message":"The thefit.com.vn domain is not verified.","name":"validation_error"}"""));

        var (sent, error) = await mailer.SendReportAsync(["owner@example.com"], "BÃ¡o cÃ¡o", "x", "<p>x</p>");

        Assert.False(sent);
        Assert.Contains("The thefit.com.vn domain is not verified.", error);
    }

    [Theory]
    [InlineData("The Fit", "The Fit <lienhe@thefit.com.vn>")]
    [InlineData("PhÃ²ng táº­p The Fit", "PhÃ²ng táº­p The Fit <lienhe@thefit.com.vn>")]
    [InlineData("The Fit, Háº¡ Long", "\"The Fit, Háº¡ Long\" <lienhe@thefit.com.vn>")]
    [InlineData(null, "lienhe@thefit.com.vn")]
    public void Sender_is_written_the_way_Resend_documents(string? name, string expected) =>
        Assert.Equal(expected, new MailSetup(name, "lienhe@thefit.com.vn", [], [], [], []).FromHeader);

    private static Mailer Mailer(FakeResend resend) => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mail:ResendApiKey"] = "re_test_key",
            ["Mail:From"] = "The Fit <lienhe@thefit.com.vn>",
        }).Build(),
        resend,
        new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), // no database: server defaults
        NullLogger<Mailer>.Instance);

    /// <summary>Stands in for api.resend.com and remembers the request.</summary>
    private sealed class FakeResend(HttpStatusCode status, string reply) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? Body { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status) { Content = new StringContent(reply, Encoding.UTF8, "application/json") };
        }
    }
}
