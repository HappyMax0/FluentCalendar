using CalendarWinUI3.Models.Accounts;
using CalendarWinUI3.Models.Utils;
using Microsoft.Windows.Widgets;
using Microsoft.Windows.Widgets.Providers;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

#nullable enable

namespace CalendarWinUI3.Widgets
{
    /// <summary>
    /// FluentCalendar 的 Windows 11 Widget Provider 实现，统一管理：
    /// - 月历小组件 (FluentCalendar_MonthlyCalendar)
    /// - 今日老黄历小组件 (FluentCalendar_TodayAlmanac)
    /// - 下个假期倒计时小组件 (FluentCalendar_HolidayCountdown)
    /// </summary>
    [ComVisible(true)]
    [Guid(ComServerHelper.WidgetProviderClsidString)]
    public sealed class FluentCalendarWidgetProvider : IWidgetProvider
    {
        private sealed class TrackedWidget
        {
            public string Id { get; init; } = string.Empty;
            public string DefinitionId { get; init; } = string.Empty;
            public WidgetSize Size { get; set; } = WidgetSize.Medium;
            public string CustomState { get; set; } = string.Empty;
            public bool IsActive { get; set; }
        }

        private static readonly ConcurrentDictionary<string, TrackedWidget> RunningWidgets = new();
        private static readonly ManualResetEvent EmptyWidgetListEvent = new(false);
        private static Timer? _dailyRefreshTimer;
        private static DateTime _lastRefreshedDay = DateTime.Today;
        private static int _initialized;

        public FluentCalendarWidgetProvider()
        {
            EnsureInitialized();
        }

        public static ManualResetEvent GetEmptyWidgetListEvent() => EmptyWidgetListEvent;

        private static void EnsureInitialized()
        {
            if (Interlocked.Exchange(ref _initialized, 1) == 1) return;

            CalendarSyncService.Start();
            RecoverRunningWidgets();

            // 每 15 分钟检查跨日并刷新活跃小组件
            _dailyRefreshTimer = new Timer(_ =>
            {
                if (DateTime.Today != _lastRefreshedDay)
                {
                    _lastRefreshedDay = DateTime.Today;
                    _ = RefreshAllWidgetsAsync();
                }
            }, null, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));
        }

        private static void RecoverRunningWidgets()
        {
            try
            {
                var infos = WidgetManager.GetDefault().GetWidgetInfos();
                if (infos == null) return;

                foreach (var info in infos)
                {
                    var ctx = info.WidgetContext;
                    RunningWidgets[ctx.Id] = new TrackedWidget
                    {
                        Id = ctx.Id,
                        DefinitionId = ctx.DefinitionId,
                        Size = ctx.Size,
                        CustomState = info.CustomState ?? string.Empty,
                        IsActive = ctx.IsActive,
                    };
                }
            }
            catch (Exception)
            {
            }
        }

        public void CreateWidget(WidgetContext widgetContext)
        {
            EmptyWidgetListEvent.Reset();

            var tracked = new TrackedWidget
            {
                Id = widgetContext.Id,
                DefinitionId = widgetContext.DefinitionId,
                Size = widgetContext.Size,
                CustomState = GetInitialCustomState(widgetContext.DefinitionId),
                IsActive = widgetContext.IsActive,
            };

            RunningWidgets[tracked.Id] = tracked;
            PushWidgetUpdate(tracked);
            _ = EnsureDataAndRefreshAsync(tracked);
        }

        public void DeleteWidget(string widgetId, string customState)
        {
            RunningWidgets.TryRemove(widgetId, out _);
            if (RunningWidgets.IsEmpty)
            {
                EmptyWidgetListEvent.Set();
            }
        }

        public void Activate(WidgetContext widgetContext)
        {
            EmptyWidgetListEvent.Reset();

            var tracked = RunningWidgets.AddOrUpdate(
                widgetContext.Id,
                _ => new TrackedWidget
                {
                    Id = widgetContext.Id,
                    DefinitionId = widgetContext.DefinitionId,
                    Size = widgetContext.Size,
                    CustomState = ReadPersistedCustomState(widgetContext.Id, widgetContext.DefinitionId),
                    IsActive = true,
                },
                (_, existing) =>
                {
                    existing.Size = widgetContext.Size;
                    existing.IsActive = true;
                    return existing;
                });

            PushWidgetUpdate(tracked);
            _ = EnsureDataAndRefreshAsync(tracked);
        }

        public void Deactivate(string widgetId)
        {
            if (RunningWidgets.TryGetValue(widgetId, out var tracked))
            {
                tracked.IsActive = false;
            }
        }

        public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
        {
            var ctx = contextChangedArgs.WidgetContext;
            var tracked = RunningWidgets.AddOrUpdate(
                ctx.Id,
                _ => new TrackedWidget
                {
                    Id = ctx.Id,
                    DefinitionId = ctx.DefinitionId,
                    Size = ctx.Size,
                    CustomState = ReadPersistedCustomState(ctx.Id, ctx.DefinitionId),
                    IsActive = ctx.IsActive,
                },
                (_, existing) =>
                {
                    existing.Size = ctx.Size;
                    existing.IsActive = ctx.IsActive;
                    return existing;
                });

            PushWidgetUpdate(tracked);
        }

        public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs)
        {
            var ctx = actionInvokedArgs.WidgetContext;
            string verb = actionInvokedArgs.Verb ?? string.Empty;
            string currentState = !string.IsNullOrWhiteSpace(actionInvokedArgs.CustomState)
                ? actionInvokedArgs.CustomState
                : ReadPersistedCustomState(ctx.Id, ctx.DefinitionId);

            var tracked = RunningWidgets.AddOrUpdate(
                ctx.Id,
                _ => new TrackedWidget
                {
                    Id = ctx.Id,
                    DefinitionId = ctx.DefinitionId,
                    Size = ctx.Size,
                    CustomState = currentState,
                    IsActive = ctx.IsActive,
                },
                (_, existing) =>
                {
                    existing.Size = ctx.Size;
                    existing.CustomState = currentState;
                    return existing;
                });

            if (tracked.DefinitionId == WidgetCardBuilder.CalendarWidgetId)
            {
                DateTime displayed = ParseDisplayedMonth(tracked.CustomState);
                DateTime next = verb switch
                {
                    "prev_month" => displayed.AddMonths(-1),
                    "next_month" => displayed.AddMonths(1),
                    "today" => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1),
                    _ => displayed,
                };
                tracked.CustomState = next.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            }

            PushWidgetUpdate(tracked);
            _ = EnsureDataAndRefreshAsync(tracked);
        }

        /// <summary>
        /// 供主应用在修改地区、周首日、语言或同步日程后调用，立即刷新所有已固定的 Windows 11 小组件。
        /// 在不支持小组件的系统或非打包运行时静默跳过。
        /// </summary>
        public static async Task RefreshAllWidgetsAsync()
        {
            try
            {
                var manager = WidgetManager.GetDefault();
                var infos = manager.GetWidgetInfos();
                if (infos == null || infos.Length == 0) return;

                // 同步当前语言/地区设置（主进程与小组件进程共享 LocalSettings）
                DateTime today = DateTime.Today;
                await HolidayProvider.GetHolidayData(today.Year);
                await HolidayProvider.GetHolidayData(today.Year + 1);

                foreach (var info in infos)
                {
                    var ctx = info.WidgetContext;
                    var tracked = new TrackedWidget
                    {
                        Id = ctx.Id,
                        DefinitionId = ctx.DefinitionId,
                        Size = ctx.Size,
                        CustomState = info.CustomState ?? GetInitialCustomState(ctx.DefinitionId),
                        IsActive = ctx.IsActive,
                    };
                    RunningWidgets[tracked.Id] = tracked;

                    if (tracked.DefinitionId == WidgetCardBuilder.CalendarWidgetId)
                    {
                        DateTime ym = ParseDisplayedMonth(tracked.CustomState);
                        await HolidayProvider.GetHolidayData(ym.Year);
                    }

                    PushWidgetUpdate(tracked);
                }
            }
            catch (Exception)
            {
                // 非 Windows 11 或无包标识调试时 WidgetManager 不可用，安全忽略
            }
        }

        private static async Task EnsureDataAndRefreshAsync(TrackedWidget tracked)
        {
            try
            {
                // 跨进程时重新同步地区偏好
                HolidayRegion savedRegion = HolidayRegionExtensions.LoadSaved();
                if (savedRegion != HolidayProvider.Region)
                    HolidayProvider.SetRegion(savedRegion);

                DateTime today = DateTime.Today;
                if (tracked.DefinitionId == WidgetCardBuilder.CalendarWidgetId)
                {
                    DateTime ym = ParseDisplayedMonth(tracked.CustomState);
                    await HolidayProvider.GetHolidayData(ym.Year);
                    if (ym.Month == 1) await HolidayProvider.GetHolidayData(ym.Year - 1);
                    if (ym.Month == 12) await HolidayProvider.GetHolidayData(ym.Year + 1);
                }
                else if (tracked.DefinitionId == WidgetCardBuilder.CountdownWidgetId)
                {
                    await HolidayProvider.GetHolidayData(today.Year);
                    await HolidayProvider.GetHolidayData(today.Year + 1);
                }
                else
                {
                    await HolidayProvider.GetHolidayData(today.Year);
                }

                PushWidgetUpdate(tracked);
            }
            catch (Exception)
            {
            }
        }

        private static void PushWidgetUpdate(TrackedWidget tracked)
        {
            try
            {
                // 每次渲染前确认读取最新的地区设置
                HolidayRegion savedRegion = HolidayRegionExtensions.LoadSaved();
                if (savedRegion != HolidayProvider.Region)
                    HolidayProvider.SetRegion(savedRegion);

                string templateJson = tracked.DefinitionId switch
                {
                    WidgetCardBuilder.CalendarWidgetId =>
                        WidgetCardBuilder.BuildMonthlyCalendarCard(ParseDisplayedMonth(tracked.CustomState), tracked.Size),
                    WidgetCardBuilder.AlmanacWidgetId =>
                        WidgetCardBuilder.BuildAlmanacCard(tracked.Size),
                    WidgetCardBuilder.CountdownWidgetId =>
                        WidgetCardBuilder.BuildHolidayCountdownCard(tracked.Size),
                    _ => WidgetCardBuilder.BuildAlmanacCard(tracked.Size),
                };

                var options = new WidgetUpdateRequestOptions(tracked.Id)
                {
                    Template = templateJson,
                    Data = "{}",
                    CustomState = tracked.CustomState ?? string.Empty,
                };

                WidgetManager.GetDefault().UpdateWidget(options);
            }
            catch (Exception)
            {
            }
        }

        private static string GetInitialCustomState(string definitionId)
        {
            if (definitionId == WidgetCardBuilder.CalendarWidgetId)
                return DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            return string.Empty;
        }

        private static string ReadPersistedCustomState(string widgetId, string definitionId)
        {
            try
            {
                var info = WidgetManager.GetDefault().GetWidgetInfo(widgetId);
                if (!string.IsNullOrWhiteSpace(info?.CustomState))
                    return info.CustomState;
            }
            catch (Exception)
            {
            }

            return GetInitialCustomState(definitionId);
        }

        private static DateTime ParseDisplayedMonth(string? customState)
        {
            if (!string.IsNullOrWhiteSpace(customState)
                && DateTime.TryParseExact(customState.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            {
                return new DateTime(dt.Year, dt.Month, 1);
            }

            return new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        }
    }
}
