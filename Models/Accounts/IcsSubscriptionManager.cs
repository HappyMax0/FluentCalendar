using CalendarWinUI3.Models.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

#nullable enable

namespace CalendarWinUI3.Models.Accounts
{
    /// <summary>
    /// 管理外部 .ics (RFC 5545) 日历订阅，持久化到应用的 LocalFolder。
    /// </summary>
    public static class IcsSubscriptionManager
    {
        private static readonly object Gate = new();
        private static List<Subscription>? _cache;

        public static event Action? Changed;

        private static string FilePath => Path.Combine(AppPaths.DataDirectory, "ics-subscriptions.json");

        public static IReadOnlyList<Subscription> GetAll()
        {
            lock (Gate)
            {
                EnsureLoaded();
                return _cache!.Select(s => new Subscription
                {
                    Id = s.Id,
                    Name = s.Name,
                    Url = s.Url,
                    IsEnabled = s.IsEnabled,
                }).ToList();
            }
        }

        public static bool HasEnabledSubscriptions()
        {
            lock (Gate)
            {
                EnsureLoaded();
                return _cache!.Any(s => s.IsEnabled && !string.IsNullOrWhiteSpace(s.Url));
            }
        }

        public static Subscription Add(string name, string url)
        {
            string trimmedUrl = (url ?? string.Empty).Trim();
            string trimmedName = string.IsNullOrWhiteSpace(name) ? trimmedUrl : name.Trim();

            var sub = new Subscription
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = trimmedName,
                Url = trimmedUrl,
                IsEnabled = true,
            };

            lock (Gate)
            {
                EnsureLoaded();
                _cache!.Add(sub);
                SaveLocked();
            }

            Changed?.Invoke();
            return sub;
        }

        public static void SetEnabled(string id, bool enabled)
        {
            bool modified = false;
            lock (Gate)
            {
                EnsureLoaded();
                var item = _cache!.FirstOrDefault(s => s.Id == id);
                if (item != null && item.IsEnabled != enabled)
                {
                    item.IsEnabled = enabled;
                    SaveLocked();
                    modified = true;
                }
            }

            if (modified) Changed?.Invoke();
        }

        public static void Remove(string id)
        {
            bool removed = false;
            lock (Gate)
            {
                EnsureLoaded();
                removed = _cache!.RemoveAll(s => s.Id == id) > 0;
                if (removed) SaveLocked();
            }

            if (removed) Changed?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (_cache != null) return;
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonSerializer.Deserialize<List<Subscription>>(File.ReadAllText(FilePath));
                    if (loaded != null)
                    {
                        foreach (var s in loaded)
                        {
                            if (string.IsNullOrWhiteSpace(s.Id))
                                s.Id = Guid.NewGuid().ToString("N");
                        }
                        _cache = loaded;
                        return;
                    }
                }
            }
            catch (Exception)
            {
            }

            _cache = new List<Subscription>();
        }

        private static void SaveLocked()
        {
            try
            {
                File.WriteAllText(FilePath, JsonSerializer.Serialize(_cache));
            }
            catch (Exception)
            {
            }
        }
    }
}
