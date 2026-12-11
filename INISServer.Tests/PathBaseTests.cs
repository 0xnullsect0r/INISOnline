using System.Net;

using Xunit;

namespace INISServer.Tests;

/// <summary>The server answers both under /api (behind the INIS website) and at the root
/// (legacy inis.nullsect0r.dev clients).</summary>
public class PathBaseTests : IClassFixture<InisAppFactory>
{
    private readonly InisAppFactory _factory;
    public PathBaseTests(InisAppFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/health")]
    [InlineData("/api/health")]
    public async Task Health_answers_with_and_without_prefix(string path)
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }
}
