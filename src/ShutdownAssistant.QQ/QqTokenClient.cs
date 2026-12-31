using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ShutdownAssistant.QQ;

public sealed class QqTokenClient(HttpClient http)
{
    public async Task<string> GetAccessTokenAsync(QqOptions options, CancellationToken ct)
    {
        if (!options.IsConfigured)
            throw new InvalidOperationException("QQ AppId/AppSecret missing.");

        using var response = await http.PostAsJsonAsync(
            "https://bots.qq.com/app/getAppAccessToken",
            new TokenRequest(options.AppId!, options.AppSecret!),
            ct);

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: ct)
                   ?? throw new InvalidOperationException("Empty token response.");
        if (string.IsNullOrWhiteSpace(body.AccessToken))
            throw new InvalidOperationException("Token response missing access_token.");
        return body.AccessToken;
    }

    private sealed record TokenRequest(
        [property: JsonPropertyName("appId")] string AppId,
        [property: JsonPropertyName("clientSecret")] string ClientSecret);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
