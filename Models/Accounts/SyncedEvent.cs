using System;

namespace CalendarWinUI3.Models.Accounts
{
    /// <summary>
    /// 从 Microsoft / Google 账户同步下来的日程（时间均为本地时间）。
    /// 全天事件：Start 为起始日 0 点，End 为结束日(不含)0 点。
    /// </summary>
    public class SyncedEvent
    {
        public string Id { get; set; } = string.Empty;

        public AccountProviderType Provider { get; set; }

        public string CalendarName { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Location { get; set; } = string.Empty;

        public bool IsAllDay { get; set; }

        public DateTime Start { get; set; }

        public DateTime End { get; set; }

        /// <summary>事件覆盖的最后一天(含)</summary>
        public DateTime LastDay
        {
            get
            {
                if (End <= Start) return Start.Date;

                // 结束时间恰好是 0 点时，该日不算在内
                return End.TimeOfDay == TimeSpan.Zero ? End.Date.AddDays(-1) : End.Date;
            }
        }
    }
}
