using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CalendarWinUI3.Models.Utils
{
    /// <summary>
    /// 一个只解析 VEVENT 基本字段的轻量 iCalendar 解析器（用于香港、澳门政府发布的公众假期 .ics）。
    /// </summary>
    internal static class IcsParser
    {
        internal sealed class IcsEvent
        {
            public string Summary { get; set; } = string.Empty;

            /// <summary>起始日期（含）</summary>
            public DateTime Start { get; set; }

            /// <summary>结束日期（不含）</summary>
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
                        if (end.HasValue && end.Value.Date > current.Start.Date)
                        {
                            // 带时间的 DTEND 若不在 0 点，则当天也算在内
                            current.EndExclusive = endHasTime && end.Value.TimeOfDay != TimeSpan.Zero
                                ? end.Value.Date.AddDays(1)
                                : end.Value.Date;
                        }
                        else
                        {
                            current.EndExclusive = current.Start.Date.AddDays(1);
                        }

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
                    case "SUMMARY":
                        current.Summary = Unescape(value);
                        break;
                    case "STATUS":
                        current.IsCancelled = value.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase);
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

                hasTime = value.Length > 8 && value[8] == 'T';
                if (hasTime && DateTime.TryParseExact(value.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var full))
                {
                    // 带 Z 的是 UTC，转换为本地时间；否则按本地时间处理
                    date = value.EndsWith("Z", StringComparison.OrdinalIgnoreCase)
                        ? DateTime.SpecifyKind(full, DateTimeKind.Utc).ToLocalTime()
                        : full;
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
