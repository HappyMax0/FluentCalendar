using CalendarWinUI3.Models;
using CalendarWinUI3.Models.Utils;
using Microsoft.Windows.Widgets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

#nullable enable

namespace CalendarWinUI3.Widgets
{
    /// <summary>
    /// 为 3 个 Windows 11 小组件生成 Adaptive Cards 1.5 JSON：
    /// 1. 月历小组件 (FluentCalendar_MonthlyCalendar) — Medium / Large
    /// 2. 今日老黄历小组件 (FluentCalendar_TodayAlmanac) — Small / Medium / Large
    /// 3. 下个假期倒计时小组件 (FluentCalendar_HolidayCountdown) — Small / Medium
    /// 全部使用语义色与主题容器，自动适配 Windows 11 浅色/深色/高对比度及系统主题色。
    /// </summary>
    public static class WidgetCardBuilder
    {
        public const string CalendarWidgetId = "FluentCalendar_MonthlyCalendar";
        public const string AlmanacWidgetId = "FluentCalendar_TodayAlmanac";
        public const string CountdownWidgetId = "FluentCalendar_HolidayCountdown";

        private const string SchemaUrl = "http://adaptivecards.io/schemas/adaptive-card.json";

        #region 1. 月历小组件

        public static string BuildMonthlyCalendarCard(DateTime displayedMonth, WidgetSize size)
        {
            DateTime today = DateTime.Today;
            DateTime monthFirst = new DateTime(displayedMonth.Year, displayedMonth.Month, 1);
            DayOfWeek firstDay = WidgetDataHelper.GetSavedFirstDayOfWeek();

            var cells = Helper.GetDayList(new DateTimeOffset(monthFirst), firstDay, isShowWeekNo: false);
            var todayAlmanac = Helper.GetChineseDay(today, today, firstDay, false);
            var weekdays = WidgetDataHelper.GetOrderedWeekdays(firstDay);

            bool isLarge = size == WidgetSize.Large;
            string monthTitle = $"{monthFirst.Year}年{monthFirst.Month}月";
            string headerTitle = Helper.AppendRocYear(monthTitle, monthFirst.Year);
            string openDateParam = (monthFirst.Year == today.Year && monthFirst.Month == today.Month ? today : monthFirst).ToString("yyyy-MM-dd");

            var body = new JsonArray();

            // 顶部：年月标题 + 翻月/回今天交互按钮
            var headerCols = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "stretch",
                    ["verticalContentAlignment"] = "center",
                    ["selectAction"] = OpenUrlAction($"fluentcalendar://calendar?date={openDateParam}"),
                    ["items"] = new JsonArray
                    {
                        TextBlock(headerTitle, size: "medium", weight: "bolder"),
                        TextBlock(
                            $"{todayAlmanac.LunarDay} · {todayAlmanac.SixtyCycleYear}",
                            size: "small",
                            isSubtle: true,
                            spacing: "none"),
                    },
                },
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "auto",
                    ["verticalContentAlignment"] = "center",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "ActionSet",
                            ["actions"] = new JsonArray
                            {
                                ExecuteAction("◀", "prev_month"),
                                ExecuteAction(Loc.Get("Widget_TodayShort", "今"), "today"),
                                ExecuteAction("▶", "next_month"),
                            },
                        },
                    },
                },
            };

            body.Add(new JsonObject
            {
                ["type"] = "ColumnSet",
                ["columns"] = headerCols,
            });

            // 星期栏
            var weekdayCols = new JsonArray();
            foreach (var dow in weekdays)
            {
                bool isWeekend = dow == DayOfWeek.Saturday || dow == DayOfWeek.Sunday;
                weekdayCols.Add(new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "stretch",
                    ["spacing"] = "none",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = Helper.GetWeekdayShortName(dow),
                            ["size"] = "small",
                            ["weight"] = "bolder",
                            ["horizontalAlignment"] = "center",
                            ["color"] = isWeekend ? "attention" : "default",
                            ["isSubtle"] = !isWeekend,
                        },
                    },
                });
            }

            body.Add(new JsonObject
            {
                ["type"] = "ColumnSet",
                ["spacing"] = "small",
                ["separator"] = true,
                ["columns"] = weekdayCols,
            });

            // 6×7 月历网格
            for (int row = 0; row < 6; row++)
            {
                var dayCols = new JsonArray();
                for (int col = 0; col < 7; col++)
                {
                    Day cell = cells[row * 7 + col];
                    string numColor = cell.IsToday
                        ? "accent"
                        : cell.IsHoliday
                            ? "good"
                            : cell.IsWorkdayOverride || cell.IsWeekend
                                ? "attention"
                                : "default";

                    var dayNum = new JsonObject
                    {
                        ["type"] = "TextBlock",
                        ["text"] = cell.DayNo.ToString(),
                        ["horizontalAlignment"] = "center",
                    };
                    if (!isLarge) dayNum["size"] = "small";
                    if (cell.IsToday || cell.IsHoliday || cell.IsWorkdayOverride) dayNum["weight"] = "bolder";
                    if (numColor != "default") dayNum["color"] = numColor;
                    if (!cell.IsCurrentMonth) dayNum["isSubtle"] = true;

                    var cellItems = new JsonArray { dayNum };

                    if (isLarge)
                    {
                        string subLabel = WidgetDataHelper.FormatCompactCellLabel(cell);
                        string subColor = cell.IsToday
                            ? "accent"
                            : cell.IsHoliday
                                ? "good"
                                : cell.IsWorkdayOverride
                                    ? "attention"
                                    : cell.IsSpecialLunarLabel
                                        ? "accent"
                                        : "default";

                        var subBlock = new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = subLabel,
                            ["size"] = "small",
                            ["spacing"] = "none",
                            ["horizontalAlignment"] = "center",
                        };
                        if (subColor != "default") subBlock["color"] = subColor;
                        if (!cell.IsCurrentMonth || (!cell.IsToday && !cell.IsHoliday && !cell.IsWorkdayOverride && !cell.IsSpecialLunarLabel))
                            subBlock["isSubtle"] = true;

                        cellItems.Add(subBlock);
                    }

                    var colObj = new JsonObject
                    {
                        ["type"] = "Column",
                        ["width"] = "stretch",
                        ["spacing"] = "none",
                        ["verticalContentAlignment"] = "center",
                        ["selectAction"] = OpenUrlAction($"fluentcalendar://calendar?date={cell.Date:yyyy-MM-dd}"),
                        ["items"] = cellItems,
                    };

                    if (cell.IsToday)
                    {
                        colObj["style"] = "emphasis";
                    }

                    dayCols.Add(colObj);
                }

                body.Add(new JsonObject
                {
                    ["type"] = "ColumnSet",
                    ["spacing"] = isLarge ? "small" : "none",
                    ["columns"] = dayCols,
                });
            }

            // 底部图例与地区
            string holidayBadge = Loc.Get("Widget_Badge_Holiday", "休");
            string workdayBadge = Loc.Get("Widget_Badge_Workday", "班");
            string regionText = WidgetDataHelper.GetRegionDisplayName(HolidayProvider.Region);

            var footerItems = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "stretch",
                    ["items"] = new JsonArray
                    {
                        TextBlock(
                            $"{holidayBadge} {Loc.Get("Holiday_DayOff", "放假")}  ·  {workdayBadge} {Loc.Get("Holiday_MakeupWork", "补班")}",
                            size: "small",
                            isSubtle: true),
                    },
                },
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "auto",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = regionText,
                            ["size"] = "small",
                            ["color"] = "accent",
                            ["horizontalAlignment"] = "right",
                        },
                    },
                },
            };

            body.Add(new JsonObject
            {
                ["type"] = "ColumnSet",
                ["spacing"] = "small",
                ["separator"] = true,
                ["selectAction"] = OpenUrlAction("fluentcalendar://holidays"),
                ["columns"] = footerItems,
            });

            return WrapCard(body);
        }

        #endregion

        #region 2. 今日老黄历小组件

        public static string BuildAlmanacCard(WidgetSize size)
        {
            DateTime today = DateTime.Today;
            var almanac = Helper.GetChineseDay(today, today, WidgetDataHelper.GetSavedFirstDayOfWeek(), false);

            string weekday = string.Format(Loc.Get("Weekday_ShortPrefix", "周{0}"), Helper.GetWeekdayShortName(today.DayOfWeek));
            string solarDate = Helper.AppendRocYear($"{today.Year}/{today.Month}/{today.Day}", today.Year);
            string noneText = Loc.Get("Almanac_NoneValue", "无");

            int maxItems = size == WidgetSize.Small ? 3 : 6;
            string yiText = WidgetDataHelper.FormatAlmanacItems(almanac.RecommendList, maxItems, noneText);
            string jiText = WidgetDataHelper.FormatAlmanacItems(almanac.AvoidList, maxItems, noneText);
            string yiShort = Loc.Get("Widget_Almanac_Yi", "宜");
            string jiShort = Loc.Get("Widget_Almanac_Ji", "忌");

            var body = new JsonArray();

            // 头部：公历日期 + 星期 + 法定休/班标记
            var headerCols = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "stretch",
                    ["items"] = new JsonArray
                    {
                        TextBlock($"{solarDate} · {weekday}", size: "small", isSubtle: true),
                    },
                },
            };

            if (almanac.HasHolidayBanner)
            {
                string badge = almanac.IsHolidayOffDay
                    ? Loc.Get("Widget_Badge_Holiday", "休")
                    : Loc.Get("Widget_Badge_Workday", "班");
                headerCols.Add(new JsonObject
                {
                    ["type"] = "Column",
                    ["width"] = "auto",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = $"{badge} {almanac.HolidayName}",
                            ["size"] = "small",
                            ["weight"] = "bolder",
                            ["color"] = almanac.IsHolidayOffDay ? "good" : "attention",
                            ["horizontalAlignment"] = "right",
                        },
                    },
                });
            }

            body.Add(new JsonObject
            {
                ["type"] = "ColumnSet",
                ["columns"] = headerCols,
            });

            // 农历大字 + 干支生肖
            body.Add(new JsonObject
            {
                ["type"] = "TextBlock",
                ["text"] = $"{almanac.LunarDay}  ({almanac.ZodiacBadge})",
                ["size"] = size == WidgetSize.Small ? "medium" : "large",
                ["weight"] = "bolder",
                ["color"] = "accent",
                ["spacing"] = "small",
                ["wrap"] = true,
            });

            body.Add(TextBlock(almanac.SixtyCycle, size: "small", isSubtle: true, spacing: "none"));

            if (size == WidgetSize.Small)
            {
                // Small：紧凑 2 行宜忌
                body.Add(new JsonObject
                {
                    ["type"] = "TextBlock",
                    ["text"] = $"**{yiShort}**  {yiText}",
                    ["size"] = "small",
                    ["color"] = "good",
                    ["spacing"] = "small",
                    ["wrap"] = false,
                });
                body.Add(new JsonObject
                {
                    ["type"] = "TextBlock",
                    ["text"] = $"**{jiShort}**  {jiText}",
                    ["size"] = "small",
                    ["color"] = "attention",
                    ["spacing"] = "none",
                    ["wrap"] = false,
                });
            }
            else
            {
                // Medium / Large：双色语义卡片展示宜/忌
                body.Add(new JsonObject
                {
                    ["type"] = "Container",
                    ["style"] = "good",
                    ["spacing"] = "small",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = $"**{yiShort}**  {yiText}",
                            ["size"] = "small",
                            ["wrap"] = true,
                        },
                    },
                });

                body.Add(new JsonObject
                {
                    ["type"] = "Container",
                    ["style"] = "attention",
                    ["spacing"] = "small",
                    ["items"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "TextBlock",
                            ["text"] = $"**{jiShort}**  {jiText}",
                            ["size"] = "small",
                            ["wrap"] = true,
                        },
                    },
                });

                // 建星 / 五行 / 节气或节日
                var metaParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(almanac.Duty))
                    metaParts.Add(string.Format(Loc.Get("Almanac_DutyFormat", "{0}执位"), almanac.Duty));
                if (!string.IsNullOrWhiteSpace(almanac.FiveElements))
                    metaParts.Add(almanac.FiveElements);
                string? special = !string.IsNullOrWhiteSpace(almanac.LunarFestival) ? almanac.LunarFestival
                    : !string.IsNullOrWhiteSpace(almanac.SolarFestival) ? almanac.SolarFestival
                    : almanac.SolarTerms;
                if (!string.IsNullOrWhiteSpace(special))
                    metaParts.Add(special);

                if (metaParts.Count > 0)
                {
                    body.Add(TextBlock(string.Join(" · ", metaParts), size: "small", isSubtle: true, spacing: "small"));
                }
            }

            if (size == WidgetSize.Large)
            {
                // Large：完整神煞、胎神、彭祖、星宿 + 今日同步日程
                var facts = new JsonArray
                {
                    Fact(Loc.Get("Widget_Almanac_GoodGods", "吉神宜趋"), string.IsNullOrWhiteSpace(almanac.GoodGods) ? noneText : almanac.GoodGods),
                    Fact(Loc.Get("Widget_Almanac_BadGods", "凶神宜忌"), string.IsNullOrWhiteSpace(almanac.BadGods) ? noneText : almanac.BadGods),
                    Fact(Loc.Get("Widget_Almanac_FetusDay", "今日胎神"), almanac.FetusDay ?? noneText),
                    Fact(Loc.Get("Widget_Almanac_PengZu", "彭祖百忌"), almanac.PengZu ?? noneText),
                    Fact(Loc.Get("Widget_Almanac_NineStar", "日九星"), almanac.NineStar ?? noneText),
                    Fact(Loc.Get("Widget_Almanac_TwentyEightStar", "二十八宿"), almanac.TwentyEightStar ?? noneText),
                };

                body.Add(new JsonObject
                {
                    ["type"] = "FactSet",
                    ["separator"] = true,
                    ["spacing"] = "medium",
                    ["facts"] = facts,
                });

                if (almanac.HasSyncedEvents)
                {
                    body.Add(TextBlock(Loc.Get("Widget_Almanac_TodayEvents", "今日日程"), size: "small", weight: "bolder", spacing: "medium", separator: true));
                    foreach (var ev in almanac.SyncedEvents.Take(3))
                    {
                        body.Add(new JsonObject
                        {
                            ["type"] = "Container",
                            ["style"] = "emphasis",
                            ["spacing"] = "small",
                            ["items"] = new JsonArray
                            {
                                TextBlock(ev.Summary, size: "small", weight: "bolder"),
                                TextBlock(ev.TimeLineText ?? string.Empty, size: "small", isSubtle: true, spacing: "none"),
                            },
                        });
                    }
                }
            }

            return WrapCard(body, selectAction: OpenUrlAction($"fluentcalendar://almanac?date={today:yyyy-MM-dd}"));
        }

        #endregion

        #region 3. 下个假期倒计时小组件

        public static string BuildHolidayCountdownCard(WidgetSize size)
        {
            DateTime today = DateTime.Today;
            var currentGroups = WidgetDataHelper.GetHolidayGroups(today.Year);
            var nextGroups = WidgetDataHelper.GetHolidayGroups(today.Year + 1);
            var snapshot = WidgetDataHelper.ComputeHolidayCountdown(today, currentGroups, nextGroups);

            string regionLabel = WidgetDataHelper.GetRegionDisplayName(HolidayProvider.Region);
            var activeHoliday = snapshot.CurrentHoliday;
            var targetHoliday = snapshot.NextHoliday ?? activeHoliday;
            int? daysUntil = snapshot.NextHoliday != null ? snapshot.DaysUntilNext : (activeHoliday != null ? 0 : null);

            var body = new JsonArray();

            // 头部：正在假期中提示 或 下个假期引导 + 地区标签
            string kickerText = activeHoliday != null
                ? string.Format(Loc.Get("Widget_Countdown_InHoliday", "正值 {0} · 余 {1} 天"), activeHoliday.Name, snapshot.CurrentHolidayRemainingDays)
                : Loc.Get("Widget_Countdown_Kicker", "下个法定节假日");

            body.Add(new JsonObject
            {
                ["type"] = "ColumnSet",
                ["columns"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["type"] = "Column",
                        ["width"] = "stretch",
                        ["items"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["type"] = "TextBlock",
                                ["text"] = kickerText,
                                ["size"] = "small",
                                ["weight"] = activeHoliday != null ? "bolder" : "default",
                                ["color"] = activeHoliday != null ? "good" : "default",
                                ["isSubtle"] = activeHoliday == null,
                                ["wrap"] = false,
                            },
                        },
                    },
                    new JsonObject
                    {
                        ["type"] = "Column",
                        ["width"] = "auto",
                        ["items"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["type"] = "TextBlock",
                                ["text"] = regionLabel,
                                ["size"] = "small",
                                ["color"] = "accent",
                                ["horizontalAlignment"] = "right",
                            },
                        },
                    },
                },
            });

            // 主区域：左（假期名称 + 起止日期 + 补班提醒），右（醒目倒计时数字框）
            var leftItems = new JsonArray();
            var rightItems = new JsonArray();

            if (targetHoliday != null)
            {
                leftItems.Add(TextBlock(targetHoliday.Name, size: size == WidgetSize.Small ? "large" : "extraLarge", weight: "bolder", spacing: "none"));

                string rangeStr = WidgetDataHelper.FormatDateRange(targetHoliday.OffDays);
                string offDaysStr = string.Format(Loc.Get("Holiday_OffDaysCount", "放假（{0}天）"), targetHoliday.OffDays.Count);
                string summary = string.IsNullOrEmpty(rangeStr) ? offDaysStr : $"{rangeStr} · {offDaysStr}";
                if (targetHoliday.FirstOffDay is DateTime firstOff && Helper.ShowRocYear)
                    summary = Helper.AppendRocYear(summary, firstOff.Year);

                leftItems.Add(TextBlock(summary, size: "small", isSubtle: true, spacing: "small"));

                if (size != WidgetSize.Small && targetHoliday.WorkDays.Count > 0)
                {
                    string workBadge = Loc.Get("Widget_Badge_Workday", "班");
                    string workStr = string.Format(
                        Loc.Get("Widget_Countdown_MakeupSummary", "补班：{0}"),
                        WidgetDataHelper.FormatShortDates(targetHoliday.WorkDays));
                    leftItems.Add(new JsonObject
                    {
                        ["type"] = "TextBlock",
                        ["text"] = $"[{workBadge}] {workStr}",
                        ["size"] = "small",
                        ["color"] = "attention",
                        ["weight"] = "bolder",
                        ["spacing"] = "small",
                        ["wrap"] = true,
                    });
                }

                if (daysUntil == 0)
                {
                    rightItems.Add(new JsonObject
                    {
                        ["type"] = "TextBlock",
                        ["text"] = Loc.Get("Holiday_Countdown_Today", "就是今天"),
                        ["size"] = "medium",
                        ["weight"] = "bolder",
                        ["color"] = "good",
                        ["horizontalAlignment"] = "center",
                    });
                }
                else
                {
                    rightItems.Add(new JsonObject
                    {
                        ["type"] = "TextBlock",
                        ["text"] = Loc.Get("Widget_Countdown_InPrefix", "还有"),
                        ["size"] = "small",
                        ["isSubtle"] = true,
                        ["horizontalAlignment"] = "center",
                    });
                    rightItems.Add(new JsonObject
                    {
                        ["type"] = "TextBlock",
                        ["text"] = $"{daysUntil ?? 0}",
                        ["size"] = "extraLarge",
                        ["weight"] = "bolder",
                        ["color"] = "good",
                        ["spacing"] = "none",
                        ["horizontalAlignment"] = "center",
                    });
                    rightItems.Add(new JsonObject
                    {
                        ["type"] = "TextBlock",
                        ["text"] = Loc.Get("Interval_Days", "天"),
                        ["size"] = "small",
                        ["color"] = "good",
                        ["spacing"] = "none",
                        ["horizontalAlignment"] = "center",
                    });
                }
            }
            else
            {
                leftItems.Add(TextBlock(Loc.Get("Widget_Countdown_Empty", "暂无近期假期数据"), size: "medium", weight: "bolder"));
                rightItems.Add(new JsonObject
                {
                    ["type"] = "TextBlock",
                    ["text"] = "—",
                    ["size"] = "extraLarge",
                    ["isSubtle"] = true,
                    ["horizontalAlignment"] = "center",
                });
            }

            body.Add(new JsonObject
            {
                ["type"] = "ColumnSet",
                ["spacing"] = "small",
                ["columns"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["type"] = "Column",
                        ["width"] = "stretch",
                        ["verticalContentAlignment"] = "center",
                        ["items"] = leftItems,
                    },
                    new JsonObject
                    {
                        ["type"] = "Column",
                        ["width"] = "auto",
                        ["minHeight"] = size == WidgetSize.Small ? "64px" : "76px",
                        ["verticalContentAlignment"] = "center",
                        ["style"] = "emphasis",
                        ["items"] = rightItems,
                    },
                },
            });

            // Medium 底部：下个节气 + 再下个假期
            if (size != WidgetSize.Small)
            {
                var footerCols = new JsonArray();

                if (snapshot.NextSolarTerm is SolarTermDay term)
                {
                    string termText = string.Format(
                        Loc.Get("Widget_Countdown_NextTerm", "下个节气：{0} ({1})"),
                        term.Name,
                        $"{term.Date.Month}/{term.Date.Day}");
                    footerCols.Add(new JsonObject
                    {
                        ["type"] = "Column",
                        ["width"] = "stretch",
                        ["items"] = new JsonArray { TextBlock(termText, size: "small", isSubtle: true) },
                    });
                }

                if (snapshot.FollowingHoliday is WidgetHolidayGroup following && following.FirstOffDay is DateTime followDate)
                {
                    string followText = string.Format(
                        Loc.Get("Widget_Countdown_Following", "再下个：{0} ({1})"),
                        following.Name,
                        $"{followDate.Month}/{followDate.Day}");
                    footerCols.Add(new JsonObject
                    {
                        ["type"] = "Column",
                        ["width"] = "auto",
                        ["items"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["type"] = "TextBlock",
                                ["text"] = followText,
                                ["size"] = "small",
                                ["color"] = "accent",
                                ["horizontalAlignment"] = "right",
                            },
                        },
                    });
                }

                if (footerCols.Count > 0)
                {
                    body.Add(new JsonObject
                    {
                        ["type"] = "ColumnSet",
                        ["spacing"] = "medium",
                        ["separator"] = true,
                        ["columns"] = footerCols,
                    });
                }
            }

            return WrapCard(body, selectAction: OpenUrlAction("fluentcalendar://holidays"));
        }

        #endregion

        #region Adaptive Card JSON 辅助构造

        private static string WrapCard(JsonArray body, JsonObject? selectAction = null)
        {
            var card = new JsonObject
            {
                ["$schema"] = SchemaUrl,
                ["type"] = "AdaptiveCard",
                ["version"] = "1.5",
                ["body"] = body,
            };

            if (selectAction != null)
                card["selectAction"] = selectAction;

            return card.ToJsonString();
        }

        private static JsonObject TextBlock(
            string text,
            string size = "default",
            string weight = "default",
            bool isSubtle = false,
            string? spacing = null,
            bool separator = false)
        {
            var obj = new JsonObject
            {
                ["type"] = "TextBlock",
                ["text"] = text,
                ["size"] = size,
                ["weight"] = weight,
                ["isSubtle"] = isSubtle,
                ["wrap"] = true,
            };
            if (spacing != null) obj["spacing"] = spacing;
            if (separator) obj["separator"] = true;
            return obj;
        }

        private static JsonObject Fact(string title, string value) => new()
        {
            ["title"] = title,
            ["value"] = value,
        };

        private static JsonObject ExecuteAction(string title, string verb) => new()
        {
            ["type"] = "Action.Execute",
            ["title"] = title,
            ["verb"] = verb,
        };

        private static JsonObject OpenUrlAction(string url) => new()
        {
            ["type"] = "Action.OpenUrl",
            ["url"] = url,
        };

        #endregion
    }
}
