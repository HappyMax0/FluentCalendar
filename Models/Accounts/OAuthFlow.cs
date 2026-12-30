using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

#nullable enable

namespace CalendarWinUI3.Models.Accounts
{
    public sealed class AccountException : Exception
    {
        /// <summary>刷新令牌已失效(用户撤销授权/密码变更等)，需要重新连接账户</summary>
        public bool NeedsReconnect { get; }

        public AccountException(string message, bool needsReconnect = false) : base(message)
        {
            NeedsReconnect = needsReconnect;
        }
    }

    internal sealed class OAuthEndpoints
    {
        public string AuthorizeUrl { get; init; } = string.Empty;
        public string TokenUrl { get; init; } = string.Empty;
        public string Scope { get; init; } = string.Empty;

        /// <summary>回调地址主机名。Microsoft 要求 localhost，Google 推荐 127.0.0.1</summary>
        public string RedirectHost { get; init; } = "127.0.0.1";

        /// <summary>附加到授权请求的固定参数</summary>
        public Dictionary<string, string> ExtraAuthorizeParameters { get; init; } = new();
    }

    internal sealed class OAuthTokenResult
    {
        public string AccessToken { get; set; } = string.Empty;
        public string? RefreshToken { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
    }

    /// <summary>
    /// 桌面应用的 OAuth 2.0 授权码 + PKCE 流程：用系统浏览器登录，通过本机回环地址接收回调（RFC 8252）。
    /// 不使用内嵌浏览器，应用不接触用户密码。
    /// </summary>
    internal static class OAuthFlow
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        public static async Task<OAuthTokenResult> AuthorizeAsync(
            OAuthEndpoints endpoints,
            string clientId,
            string? clientSecret,
            Func<Uri, Task> openBrowser,
            CancellationToken token)
        {
            string verifier = Base64Url(RandomNumberGenerator.GetBytes(48));
            string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            string state = Base64Url(RandomNumberGenerator.GetBytes(16));

            var v4 = new TcpListener(IPAddress.Loopback, 0);
            v4.Start();
            int port = ((IPEndPoint)v4.LocalEndpoint).Port;

            // localhost 可能被浏览器解析到 ::1，所以尽量也监听 IPv6 回环
            TcpListener? v6 = null;
            try
            {
                v6 = new TcpListener(IPAddress.IPv6Loopback, port);
                v6.Start();
            }
            catch (Exception)
            {
                v6 = null;
            }

            try
            {
                string redirectUri = $"http://{endpoints.RedirectHost}:{port}/";

                var query = new Dictionary<string, string>
                {
                    ["client_id"] = clientId,
                    ["response_type"] = "code",
                    ["redirect_uri"] = redirectUri,
                    ["scope"] = endpoints.Scope,
                    ["state"] = state,
                    ["code_challenge"] = challenge,
                    ["code_challenge_method"] = "S256",
                };
                foreach (var kv in endpoints.ExtraAuthorizeParameters) query[kv.Key] = kv.Value;

                await openBrowser(new Uri(endpoints.AuthorizeUrl + "?" + BuildQuery(query)));

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMinutes(5));

                var response = await WaitForRedirectAsync(v4, v6, timeout.Token);

                if (response.TryGetValue("error", out var error))
                {
                    response.TryGetValue("error_description", out var desc);
                    throw new AccountException(string.IsNullOrEmpty(desc) ? error : desc);
                }

                if (!response.TryGetValue("state", out var returnedState) || returnedState != state)
                    throw new AccountException("State mismatch.");

                if (!response.TryGetValue("code", out var code) || string.IsNullOrEmpty(code))
                    throw new AccountException("No authorization code returned.");

                var form = new Dictionary<string, string>
                {
                    ["client_id"] = clientId,
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["redirect_uri"] = redirectUri,
                    ["code_verifier"] = verifier,
                };
                if (!string.IsNullOrEmpty(clientSecret)) form["client_secret"] = clientSecret;

                return await PostTokenAsync(endpoints.TokenUrl, form, token);
            }
            finally
            {
                v4.Stop();
                v6?.Stop();
            }
        }

        public static Task<OAuthTokenResult> RefreshAsync(
            OAuthEndpoints endpoints,
            string clientId,
            string? clientSecret,
            string refreshToken,
            CancellationToken token)
        {
            var form = new Dictionary<string, string>
            {
                ["client_id"] = clientId,
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
                ["scope"] = endpoints.Scope,
            };
            if (!string.IsNullOrEmpty(clientSecret)) form["client_secret"] = clientSecret;

            return PostTokenAsync(endpoints.TokenUrl, form, token);
        }

        private static async Task<OAuthTokenResult> PostTokenAsync(string url, Dictionary<string, string> form, CancellationToken token)
        {
            using var response = await Http.PostAsync(url, new FormUrlEncodedContent(form), token);
            string body = await response.Content.ReadAsStringAsync(token);

            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(body);
            }
            catch (JsonException)
            {
                throw new AccountException($"HTTP {(int)response.StatusCode}");
            }

            using (doc)
            {
                var root = doc.RootElement;

                if (!response.IsSuccessStatusCode || root.TryGetProperty("error", out _))
                {
                    string error = root.TryGetProperty("error", out var e) ? e.GetString() ?? string.Empty : string.Empty;
                    string desc = root.TryGetProperty("error_description", out var d) ? d.GetString() ?? string.Empty : string.Empty;
                    bool revoked = error == "invalid_grant" || error == "interaction_required";
                    throw new AccountException(string.IsNullOrEmpty(desc) ? (string.IsNullOrEmpty(error) ? $"HTTP {(int)response.StatusCode}" : error) : desc, revoked);
                }

                int expiresIn = root.TryGetProperty("expires_in", out var ex) && ex.TryGetInt32(out var seconds) ? seconds : 3600;

                return new OAuthTokenResult
                {
                    AccessToken = root.GetProperty("access_token").GetString() ?? string.Empty,
                    RefreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null,
                    // 提前 1 分钟视为过期
                    ExpiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn) - 60),
                };
            }
        }

        private static async Task<Dictionary<string, string>> WaitForRedirectAsync(TcpListener v4, TcpListener? v6, CancellationToken token)
        {
            using var acceptCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            var pending = new List<(TcpListener Listener, Task<TcpClient> Accept)>
            {
                (v4, v4.AcceptTcpClientAsync(acceptCts.Token).AsTask())
            };
            if (v6 != null) pending.Add((v6, v6.AcceptTcpClientAsync(acceptCts.Token).AsTask()));

            try
            {
                while (true)
                {
                    var finished = await Task.WhenAny(pending.Select(p => p.Accept));
                    var entry = pending.First(p => p.Accept == finished);
                    pending.Remove(entry);

                    using TcpClient client = await finished;

                    var parameters = await ReadRequestAsync(client, token);
                    if (parameters != null && (parameters.ContainsKey("code") || parameters.ContainsKey("error")))
                        return parameters;

                    // 继续监听同一个地址，忽略 favicon 等无关请求
                    pending.Add((entry.Listener, entry.Listener.AcceptTcpClientAsync(acceptCts.Token).AsTask()));
                }
            }
            finally
            {
                acceptCts.Cancel();
                foreach (var item in pending)
                {
                    _ = item.Accept.ContinueWith(
                        t =>
                        {
                            if (t.IsCompletedSuccessfully) t.Result.Dispose();
                        },
                        TaskScheduler.Default);
                }
            }
        }

        private static async Task<Dictionary<string, string>?> ReadRequestAsync(TcpClient client, CancellationToken token)
        {
            try
            {
                using var stream = client.GetStream();
                var buffer = new byte[8192];
                int read = await stream.ReadAsync(buffer, token);
                string request = Encoding.UTF8.GetString(buffer, 0, read);

                // GET /?code=xxx&state=yyy HTTP/1.1
                string firstLine = request.Split('\n')[0].Trim();
                var parts = firstLine.Split(' ');
                var result = new Dictionary<string, string>();
                bool hasResult = false;

                if (parts.Length >= 2)
                {
                    int q = parts[1].IndexOf('?');
                    if (q >= 0)
                    {
                        foreach (var pair in parts[1].Substring(q + 1).Split('&', StringSplitOptions.RemoveEmptyEntries))
                        {
                            int eq = pair.IndexOf('=');
                            string key = Uri.UnescapeDataString((eq >= 0 ? pair.Substring(0, eq) : pair).Replace('+', ' '));
                            string value = eq >= 0 ? Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' ')) : string.Empty;
                            result[key] = value;
                        }

                        hasResult = result.ContainsKey("code") || result.ContainsKey("error");
                    }
                }

                string html = hasResult && result.ContainsKey("code")
                    ? "<html><head><meta charset=\"utf-8\"><title>FluentCalendar</title></head><body style=\"font-family:Segoe UI,sans-serif;text-align:center;margin-top:20vh\"><h2>&#10003; 已连接 / Connected</h2><p>可以关闭此页面并返回 FluentCalendar。<br/>You can close this tab and return to FluentCalendar.</p></body></html>"
                    : "<html><head><meta charset=\"utf-8\"><title>FluentCalendar</title></head><body style=\"font-family:Segoe UI,sans-serif;text-align:center;margin-top:20vh\"><h2>FluentCalendar</h2></body></html>";
                byte[] body = Encoding.UTF8.GetBytes(html);
                string header = $"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(header), token);
                await stream.WriteAsync(body, token);
                await stream.FlushAsync(token);

                return hasResult ? result : null;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string BuildQuery(Dictionary<string, string> query) =>
            string.Join("&", query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));

        private static string Base64Url(byte[] data) =>
            Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
