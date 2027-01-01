using CalendarWinUI3.Models.Utils;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.DataProtection;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System;

#nullable enable

namespace CalendarWinUI3.Models.Accounts
{
    public enum AccountProviderType
    {
        Microsoft,
        Google,
        Ics
    }

    /// <summary>
    /// 管理已连接的 Microsoft / Google 账户：登录、令牌刷新、断开。
    /// 刷新令牌使用 Windows DPAPI(当前用户)加密后保存在应用的 LocalFolder 中。
    /// </summary>
    public static class AccountManager
    {
        // ------------------------------------------------------------------
        // OAuth 客户端配置
        //
        // 本应用是开源的桌面(公共)客户端，没有也不应内置任何密钥。使用前需要各自注册应用：
        //  * Microsoft：Entra ID(Azure) 应用注册 → 平台“移动和桌面应用程序”，重定向 URI 添加 http://localhost，
        //    支持的账户类型选“任何组织目录中的账户和个人 Microsoft 账户”，API 权限添加 Calendars.Read、User.Read。
        //  * Google：Google Cloud Console → 创建“桌面应用”类型的 OAuth 客户端，并启用 Google Calendar API。
        // 填写后可直接写在下面的常量里，也可以在 设置 > 账户 中填写(保存在本机设置)。
        // ------------------------------------------------------------------
        public const string DefaultMicrosoftClientId = "";
        public const string DefaultGoogleClientId = "";
        public const string DefaultGoogleClientSecret = "";

        private static readonly OAuthEndpoints MicrosoftEndpoints = new()
        {
            AuthorizeUrl = "https://login.microsoftonline.com/common/oauth2/v2.0/authorize",
            TokenUrl = "https://login.microsoftonline.com/common/oauth2/v2.0/token",
            Scope = "offline_access openid profile User.Read Calendars.Read",
            RedirectHost = "localhost",
            ExtraAuthorizeParameters = new() { ["prompt"] = "select_account" },
        };

        private static readonly OAuthEndpoints GoogleEndpoints = new()
        {
            AuthorizeUrl = "https://accounts.google.com/o/oauth2/v2/auth",
            TokenUrl = "https://oauth2.googleapis.com/token",
            Scope = "openid email profile https://www.googleapis.com/auth/calendar.readonly",
            RedirectHost = "127.0.0.1",
            // access_type=offline + prompt=consent 才会返回 refresh_token
            ExtraAuthorizeParameters = new() { ["access_type"] = "offline", ["prompt"] = "consent select_account" },
        };

        private sealed class StoredAccount
        {
            public string RefreshToken { get; set; } = string.Empty;
            public string AccountName { get; set; } = string.Empty;
        }

        private static readonly ConcurrentDictionary<AccountProviderType, OAuthTokenResult> AccessTokens = new();
        private static readonly SemaphoreSlim TokenLock = new(1, 1);
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        /// <summary>账户连接状态变化(连接/断开)。可能在任意线程触发。</summary>
        public static event Action? AccountsChanged;

        #region 配置读写

        private static ApplicationDataContainer Settings => ApplicationData.Current.LocalSettings;

        public static string GetClientId(AccountProviderType type)
        {
            string key = type == AccountProviderType.Microsoft ? "MicrosoftClientId" : "GoogleClientId";
            string fallback = type == AccountProviderType.Microsoft ? DefaultMicrosoftClientId : DefaultGoogleClientId;
            return Settings.Values[key] is string s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : fallback;
        }

        public static string GetClientSecret(AccountProviderType type)
        {
            if (type != AccountProviderType.Google) return string.Empty;
            return Settings.Values["GoogleClientSecret"] is string s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : DefaultGoogleClientSecret;
        }

        public static void SetClientId(AccountProviderType type, string value)
        {
            Settings.Values[type == AccountProviderType.Microsoft ? "MicrosoftClientId" : "GoogleClientId"] = (value ?? string.Empty).Trim();
        }

        public static void SetClientSecret(AccountProviderType type, string value)
        {
            if (type == AccountProviderType.Google)
                Settings.Values["GoogleClientSecret"] = (value ?? string.Empty).Trim();
        }

        /// <summary>是否已填写可用的 OAuth 客户端 ID</summary>
        public static bool IsConfigured(AccountProviderType type) => !string.IsNullOrEmpty(GetClientId(type));

        #endregion

        #region 状态

        private static string AccountFile(AccountProviderType type) =>
            Path.Combine(AppPaths.GetSubDirectory("Accounts"), $"{type}.bin");

        public static bool IsConnected(AccountProviderType type) => File.Exists(AccountFile(type));

        public static string GetAccountName(AccountProviderType type) =>
            Settings.Values[$"Account_{type}_Name"] as string ?? string.Empty;

        public static IEnumerable<AccountProviderType> ConnectedProviders()
        {
            if (IsConnected(AccountProviderType.Microsoft)) yield return AccountProviderType.Microsoft;
            if (IsConnected(AccountProviderType.Google)) yield return AccountProviderType.Google;
        }

        #endregion

        #region 连接 / 断开

        /// <summary>
        /// 打开系统浏览器完成登录授权。必须在 UI 线程调用。
        /// </summary>
        public static async Task ConnectAsync(AccountProviderType type, CancellationToken token = default)
        {
            if (!IsConfigured(type))
                throw new AccountException("OAuth client id is not configured.");

            var endpoints = GetEndpoints(type);
            string clientId = GetClientId(type);
            string secret = GetClientSecret(type);

            OAuthTokenResult tokens;
            try
            {
                tokens = await OAuthFlow.AuthorizeAsync(endpoints, clientId, secret, uri => Launcher.LaunchUriAsync(uri).AsTask(), token);
            }
            catch (OperationCanceledException)
            {
                throw new AccountException("Sign-in timed out or was cancelled.");
            }

            if (string.IsNullOrEmpty(tokens.RefreshToken))
                throw new AccountException("The provider did not return a refresh token.");

            string name = await GetAccountNameFromProviderAsync(type, tokens.AccessToken, token);

            await SaveAccountAsync(type, new StoredAccount { RefreshToken = tokens.RefreshToken!, AccountName = name });
            Settings.Values[$"Account_{type}_Name"] = name;

            await TokenLock.WaitAsync(token);
            try
            {
                AccessTokens[type] = tokens;
            }
            finally
            {
                TokenLock.Release();
            }

            AccountsChanged?.Invoke();
        }

        public static void Disconnect(AccountProviderType type)
        {
            try
            {
                string file = AccountFile(type);
                if (File.Exists(file)) File.Delete(file);
            }
            catch (Exception)
            {
            }

            Settings.Values.Remove($"Account_{type}_Name");
            AccessTokens.TryRemove(type, out _);

            CalendarSyncService.RemoveProvider(type);
            AccountsChanged?.Invoke();
        }

        #endregion

        #region 令牌

        /// <summary>获取有效的访问令牌，必要时用刷新令牌换新。</summary>
        public static async Task<string> GetAccessTokenAsync(AccountProviderType type, CancellationToken token = default)
        {
            await TokenLock.WaitAsync(token);
            try
            {
                if (AccessTokens.TryGetValue(type, out var cached) && cached.ExpiresAtUtc > DateTime.UtcNow)
                    return cached.AccessToken;

                var account = await LoadAccountAsync(type) ?? throw new AccountException("Account is not connected.", true);

                OAuthTokenResult refreshed;
                try
                {
                    refreshed = await OAuthFlow.RefreshAsync(GetEndpoints(type), GetClientId(type), GetClientSecret(type), account.RefreshToken, token);
                }
                catch (AccountException)
                {
                    throw;
                }
                catch (HttpRequestException ex)
                {
                    throw new AccountException(ex.Message);
                }

                // Microsoft 会轮换刷新令牌，需要保存新的
                if (!string.IsNullOrEmpty(refreshed.RefreshToken) && refreshed.RefreshToken != account.RefreshToken)
                {
                    account.RefreshToken = refreshed.RefreshToken!;
                    await SaveAccountAsync(type, account);
                }

                AccessTokens[type] = refreshed;
                return refreshed.AccessToken;
            }
            finally
            {
                TokenLock.Release();
            }
        }

        private static OAuthEndpoints GetEndpoints(AccountProviderType type) =>
            type == AccountProviderType.Microsoft ? MicrosoftEndpoints : GoogleEndpoints;

        private static async Task<string> GetAccountNameFromProviderAsync(AccountProviderType type, string accessToken, CancellationToken token)
        {
            try
            {
                string url = type == AccountProviderType.Microsoft
                    ? "https://graph.microsoft.com/v1.0/me?$select=displayName,mail,userPrincipalName"
                    : "https://www.googleapis.com/oauth2/v3/userinfo";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                using var response = await Http.SendAsync(request, token);
                response.EnsureSuccessStatusCode();

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
                var root = doc.RootElement;

                string? name = null;
                if (type == AccountProviderType.Microsoft)
                {
                    name = GetString(root, "mail") ?? GetString(root, "userPrincipalName") ?? GetString(root, "displayName");
                }
                else
                {
                    name = GetString(root, "email") ?? GetString(root, "name");
                }

                return name ?? type.ToString();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return type.ToString();
            }
        }

        private static string? GetString(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(value.GetString())
                ? value.GetString()
                : null;

        #endregion

        #region 加密存储

        private static async Task SaveAccountAsync(AccountProviderType type, StoredAccount account)
        {
            IBuffer plain = CryptographicBuffer.ConvertStringToBinary(JsonSerializer.Serialize(account), BinaryStringEncoding.Utf8);
            IBuffer encrypted = await new DataProtectionProvider("LOCAL=user").ProtectAsync(plain);
            CryptographicBuffer.CopyToByteArray(encrypted, out byte[] bytes);
            await File.WriteAllBytesAsync(AccountFile(type), bytes);
        }

        private static async Task<StoredAccount?> LoadAccountAsync(AccountProviderType type)
        {
            try
            {
                string file = AccountFile(type);
                if (!File.Exists(file)) return null;

                IBuffer encrypted = CryptographicBuffer.CreateFromByteArray(await File.ReadAllBytesAsync(file));
                IBuffer plain = await new DataProtectionProvider().UnprotectAsync(encrypted);
                string json = CryptographicBuffer.ConvertBinaryToString(BinaryStringEncoding.Utf8, plain);
                return JsonSerializer.Deserialize<StoredAccount>(json);
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion
    }
}
