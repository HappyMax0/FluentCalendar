using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

#nullable enable

namespace CalendarWinUI3.Models.Accounts
{
    /// <summary>
    /// 通过 Microsoft Graph / Google Calendar REST API 读取日程（只读）。
    /// </summary>
    internal static class CalendarFetcher
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

        // 防止异常数据导致无限翻页
        private const int MaxPages = 40;

        public static Task<List<SyncedEvent>> FetchAsync(AccountProviderType type, string accessToken, DateTime from, DateTime to, CancellationToken token)
        {
            return type == AccountProviderType.Microsoft
                ? FetchMicrosoftAsync(accessToken, from, to, token)
                : FetchGoogleAsync(accessToken, from, to, token);
        }

        #region Microsoft Graph

        private static async Task<List<SyncedEvent>> FetchMicrosoftAsync(string accessToken, DateTime from, DateTime to, CancellationToken token)
        {
            var result = new List<SyncedEvent>();

            // 先取所有日历，再分别取区间内展开后的日程(calendarView 会展开重复事件)
            var calendars = new List<(string Id, string Name)>();
            string? url = "https://graph.microsoft.com/v1.0/me/calendars?$select=id,name&$top=50";
            for (int page = 0; url != null && page < MaxPages; page++)
            {
                using var doc = await GetJsonAsync(url, accessToken, null, token);
                foreach (var item in doc.RootElement.GetProperty("value").EnumerateArray())
                    calendars.Add((GetString(item, "id") ?? string.Empty, GetString(item, "name") ?? string.Empty));

                url = GetString(doc.RootElement, "@odata.nextLink");
            }

            string startParam = Uri.EscapeDataString(from.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            string endParam = Uri.EscapeDataString(to.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

            // 要求 Graph 直接以本机时区返回时间，全天事件的日期也就不会错位
            string timeZone = TimeZoneInfo.Local.Id;

            foreach (var (id, name) in calendars)
            {
                if (string.IsNullOrEmpty(id)) continue;

                url = $"https://graph.microsoft.com/v1.0/me/calendars/{Uri.EscapeDataString(id)}/calendarView" +
                      $"?startDateTime={startParam}&endDateTime={endParam}&$top=200" +
                      "&$select=id,subject,start,end,isAllDay,isCancelled,location";

                for (int page = 0; url != null && page < MaxPages; page++)
                {
                    using var doc = await GetJsonAsync(url, accessToken, timeZone, token);

                    foreach (var item in doc.RootElement.GetProperty("value").EnumerateArray())
                    {
                        if (item.TryGetProperty("isCancelled", out var cancelled) && cancelled.ValueKind == JsonValueKind.True) continue;

                        if (!TryParseGraphTime(item, "start", out var start) || !TryParseGraphTime(item, "end", out var end)) continue;

                        string location = item.TryGetProperty("location", out var loc) && loc.ValueKind == JsonValueKind.Object
                            ? GetString(loc, "displayName") ?? string.Empty
                            : string.Empty;

                        result.Add(new SyncedEvent
                        {
                            Id = GetString(item, "id") ?? Guid.NewGuid().ToString(),
                            Provider = AccountProviderType.Microsoft,
                            CalendarName = name,
                            Title = GetString(item, "subject") ?? string.Empty,
                            Location = location,
                            IsAllDay = item.TryGetProperty("isAllDay", out var allDay) && allDay.ValueKind == JsonValueKind.True,
                            Start = start,
                            End = end,
                        });
                    }

                    url = GetString(doc.RootElement, "@odata.nextLink");
                }
            }

            return result;
        }

        private static bool TryParseGraphTime(JsonElement item, string property, out DateTime value)
        {
            value = default;
            if (!item.TryGetProperty(property, out var obj) || obj.ValueKind != JsonValueKind.Object) return false;

            string? text = GetString(obj, "dateTime");
            // 形如 2026-12-30T09:00:00.0000000，已经是请求的本地时区时间
            return text != null && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
        }

        #endregion

        #region Google Calendar

        private static async Task<List<SyncedEvent>> FetchGoogleAsync(string accessToken, DateTime from, DateTime to, CancellationToken token)
        {
            var result = new List<SyncedEvent>();

            var calendars = new List<(string Id, string Name)>();
            string? pageToken = null;
            for (int page = 0; page < MaxPages; page++)
            {
                string listUrl = "https://www.googleapis.com/calendar/v3/users/me/calendarList?minAccessRole=reader&maxResults=250" +
                                 (pageToken == null ? string.Empty : "&pageToken=" + Uri.EscapeDataString(pageToken));
                using var doc = await GetJsonAsync(listUrl, accessToken, null, token);

                if (doc.RootElement.TryGetProperty("items", out var items))
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        string id = GetString(item, "id") ?? string.Empty;
                        if (string.IsNullOrEmpty(id)) continue;

                        // 用户在 Google 日历里取消勾选的日历不同步
                        if (item.TryGetProperty("selected", out var selected) && selected.ValueKind == JsonValueKind.False) continue;

                        // Google 自带的“节假日”日历由应用自己的节假日功能负责，避免重复
                        if (id.EndsWith("#holiday@group.v.calendar.google.com", StringComparison.OrdinalIgnoreCase)) continue;

                        calendars.Add((id, GetString(item, "summaryOverride") ?? GetString(item, "summary") ?? id));
                    }
                }

                pageToken = GetString(doc.RootElement, "nextPageToken");
                if (pageToken == null) break;
            }

            string timeMin = Uri.EscapeDataString(from.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            string timeMax = Uri.EscapeDataString(to.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

            foreach (var (id, name) in calendars)
            {
                pageToken = null;
                for (int page = 0; page < MaxPages; page++)
                {
                    string url = $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(id)}/events" +
                                 $"?singleEvents=true&orderBy=startTime&maxResults=2500&timeMin={timeMin}&timeMax={timeMax}" +
                                 "&fields=nextPageToken,items(id,status,summary,location,start,end)" +
                                 (pageToken == null ? string.Empty : "&pageToken=" + Uri.EscapeDataString(pageToken));

                    using var doc = await GetJsonAsync(url, accessToken, null, token);

                    if (doc.RootElement.TryGetProperty("items", out var items))
                    {
                        foreach (var item in items.EnumerateArray())
                        {
                            if (GetString(item, "status") == "cancelled") continue;
                            if (!TryParseGoogleTime(item, "start", out var start, out bool isAllDay) || !TryParseGoogleTime(item, "end", out var end, out _)) continue;

                            result.Add(new SyncedEvent
                            {
                                Id = GetString(item, "id") ?? Guid.NewGuid().ToString(),
                                Provider = AccountProviderType.Google,
                                CalendarName = name,
                                Title = GetString(item, "summary") ?? string.Empty,
                                Location = GetString(item, "location") ?? string.Empty,
                                IsAllDay = isAllDay,
                                Start = start,
                                End = end,
                            });
                        }
                    }

                    pageToken = GetString(doc.RootElement, "nextPageToken");
                    if (pageToken == null) break;
                }
            }

            return result;
        }

        private static bool TryParseGoogleTime(JsonElement item, string property, out DateTime value, out bool isAllDay)
        {
            value = default;
            isAllDay = false;
            if (!item.TryGetProperty(property, out var obj) || obj.ValueKind != JsonValueKind.Object) return false;

            string? date = GetString(obj, "date");
            if (date != null)
            {
                isAllDay = true;
                return DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
            }

            string? dateTime = GetString(obj, "dateTime");
            if (dateTime != null && DateTimeOffset.TryParse(dateTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto))
            {
                value = dto.LocalDateTime;
                return true;
            }

            return false;
        }

        #endregion

        private static async Task<JsonDocument> GetJsonAsync(string url, string accessToken, string? graphTimeZone, CancellationToken token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            if (graphTimeZone != null) request.Headers.TryAddWithoutValidation("Prefer", $"outlook.timezone=\"{graphTimeZone}\"");

            using var response = await Http.SendAsync(request, token);
            string body = await response.Content.ReadAsStringAsync(token);

            if (!response.IsSuccessStatusCode)
            {
                bool unauthorized = response.StatusCode == System.Net.HttpStatusCode.Unauthorized;
                throw new AccountException($"HTTP {(int)response.StatusCode}: {Truncate(body, 200)}", unauthorized);
            }

            return JsonDocument.Parse(body);
        }

        private static string? GetString(JsonElement element, string property) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        private static string Truncate(string text, int length) => text.Length <= length ? text : text.Substring(0, length) + "...";
    }
}
