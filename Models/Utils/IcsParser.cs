using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CalendarWinUI3.Models.Utils
{
    /// <summary>
    /// 轻量 RFC 5545 iCalendar (.ics) VEVENT 解析器，同时用于香港/澳门公众假期与用户自定义 ICS 日历订阅。
    /// </summary>
    internal static class IcsParser
    {
        internal sealed class IcsEvent
        {
            public string Uid { get; set; } = string.Empty;
            public string Summary { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
            public string Location { get; set; } = string.Empty;

            /// <summary>起始时间（本地时间）</summary>
            public DateTime Start { get; set; }

            /// <summary>结束时间（全天事件为不含结束日 0 点；定时事件为结束时刻）</summary>
            public DateTime EndExclusive { get; set; }

            /// <summary>DTSTART 是否为纯日期（全天事件）</summary>
            public bool IsAllDay { get; set; }

            public bool IsCancelled { get; set; }
        }

        public static List<IcsEvent> Parse(string text)
        {
            var result = new List<IcsEvent>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            // 去掉折行(RFC 5545: 以空格/制表符开头的行属于上一行)
            var lines = new List<string>();
            foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                if (raw.Length > 0 && (raw[0] == ' ' || raw[0] == '\t') && lines.Count > 0)
                    lines[lines.Count - 1] += raw.Substring(1);
                else
                    lines.Add(raw);
            }

            IcsEvent current = null;
            DateTime? end = null;
            bool endHasTime = false;

            foreach (var line in lines)
            {
                if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    current = new IcsEvent();
                    end = null;
                    endHasTime = false;
                    continue;
                }

                if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    if (current != null && current.Start != default)
                    {
                        if (end.HasValue && end.Value > current.Start)
                        {
                            if (current.IsAllDay)
                            {
                                // 带时间的 DTEND 若不在 0 点，则当天也算在内
                                current.EndExclusive = endHasTime && end.Value.TimeOfDay != TimeSpan.Zero
                                    ? end.Value.Date.AddDays(1)
                                    : end.Value.Date;
                            }
                            else
                            {
                                current.EndExclusive = end.Value;
                            }
                        }
                        else
                        {
                            current.EndExclusive = current.IsAllDay
                                ? current.Start.Date.AddDays(1)
                                : current.Start.AddHours(1);
                        }

                        if (string.IsNullOrEmpty(current.Uid))
                            current.Uid = $"{current.Summary}_{current.Start:yyyyMMddHHmmss}";

                        result.Add(current);
                    }

                    current = null;
                    continue;
                }

                if (current == null) continue;

                int colon = line.IndexOf(':');
                if (colon <= 0) continue;

                string name = line.Substring(0, colon);
                string value = line.Substring(colon + 1);
                int semicolon = name.IndexOf(';');
                string paramText = string.Empty;
                if (semicolon >= 0)
                {
                    paramText = name.Substring(semicolon + 1);
                    name = name.Substring(0, semicolon);
                }

                switch (name.ToUpperInvariant())
                {
                    case "UID":
                        current.Uid = value.Trim();
                        break;
                    case "SUMMARY":
                        current.Summary = Unescape(value);
                        break;
                    case "DESCRIPTION":
                        current.Description = Unescape(value);
                        break;
                    case "LOCATION":
                        current.Location = Unescape(value);
                        break;
                    case "STATUS":
                        current.IsCancelled = value.Trim().Equals("CANCELLED", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "DTSTART":
                        if (TryParseDate(value, paramText, out var start, out var startHasTime))
                        {
                            current.Start = start;
                            current.IsAllDay = !startHasTime;
                        }
                        break;
                    case "DTEND":
                        if (TryParseDate(value, paramText, out var e, out var eHasTime))
                        {
                            end = e;
                            endHasTime = eHasTime;
                        }
                        break;
                }
            }

            return result;
        }

        private static bool TryParseDate(string value, string paramText, out DateTime date, out bool hasTime)
        {
            date = default;
            hasTime = false;
            value = value.Trim();

            if (value.Length >= 8 && int.TryParse(value.AsSpan(0, 4), out int y)
                && int.TryParse(value.AsSpan(4, 2), out int m)
                && int.TryParse(value.AsSpan(6, 2), out int d))
            {
                try
                {
                    date = new DateTime(y, m, d);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return false;
                }

                hasTime = value.Length >= 15 && value[8] == 'T';
                if (hasTime)
                {
                    bool isUtc = value.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
                    string clean = value.TrimEnd('Z', 'z');
                    if (clean.Length > 15) clean = clean.Substring(0, 15);
                    if (DateTime.TryParseExact(clean, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var full))
                    {
                        // 带 Z 的是 UTC，转换为本地时间；否则按本地时间处理
                        date = isUtc
                            ? DateTime.SpecifyKind(full, DateTimeKind.Utc).ToLocalTime()
                            : full;
                    }
                }

                return true;
            }

            return false;
        }

        private static string Unescape(string value)
        {
            if (value.IndexOf('\\') < 0) return value.Trim();

            var sb = new StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' && i + 1 < value.Length)
                {
                    char n = value[++i];
                    sb.Append(n == 'n' || n == 'N' ? '\n' : n);
                }
                else
                {
                    sb.Append(c);
                }
            }

            return sb.ToString().Trim();
        }
    }
}
