using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace ShutdownAssistant.QQ;

public sealed class QqReplyClient(HttpClient http, ILogger<QqReplyClient> log)
{
    public async Task SendC2CTextAsync(string accessToken, string openId, string text, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"https://api.sgroup.qq.com/v2/users/{openId}/messages");
        req.Headers.Authorization = new AuthenticationHeaderValue("QQBot", accessToken);
        req.Content = JsonContent.Create(new
        {
            content = text,
            msg_type = 0
        });

        using var resp = await http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode)
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            log.LogWarning("QQ reply failed {Status}: {Body}", (int)resp.StatusCode, body);
        }
    }
}
