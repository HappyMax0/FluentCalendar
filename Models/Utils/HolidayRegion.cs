using System;
using System.Linq;
using Windows.Globalization;
using Windows.Storage;
using Windows.System.UserProfile;

namespace CalendarWinUI3.Models.Utils
{
    /// <summary>
    /// 节假日所属地区
    /// </summary>
    public enum HolidayRegion
    {
        China,
        HongKong,
        Macau,
        Taiwan
    }

    public static class HolidayRegionExtensions
    {
        public const string SettingKey = "HolidayRegion";

        public static string ToCode(this HolidayRegion region) => region switch
        {
            HolidayRegion.HongKong => "HK",
            HolidayRegion.Macau => "MO",
            HolidayRegion.Taiwan => "TW",
            _ => "CN",
        };

        public static HolidayRegion FromCode(string code, HolidayRegion fallback = HolidayRegion.China)
        {
            return (code ?? string.Empty).Trim().ToUpperInvariant() switch
            {
                "CN" => HolidayRegion.China,
                "HK" => HolidayRegion.HongKong,
                "MO" => HolidayRegion.Macau,
                "TW" => HolidayRegion.Taiwan,
                _ => fallback,
            };
        }

        /// <summary>
        /// 读取用户选择的地区；未设置时按系统“国家或地区”推断，默认中国大陆。
        /// </summary>
        public static HolidayRegion LoadSaved()
        {
            try
            {
                if (ApplicationData.Current.LocalSettings.Values[SettingKey] is string saved && !string.IsNullOrEmpty(saved))
                    return FromCode(saved);

                return FromCode(GlobalizationPreferences.HomeGeographicRegion);
            }
            catch (Exception)
            {
                return HolidayRegion.China;
            }
        }

        public static void Save(this HolidayRegion region)
        {
            ApplicationData.Current.LocalSettings.Values[SettingKey] = region.ToCode();
        }

        /// <summary>
        /// 当前界面语言对应的节假日名称语言：sc 简体、tc 繁体、en 英文。
        /// </summary>
        public static string GetContentLanguage()
        {
            string lang = string.Empty;
            try
            {
                lang = ApplicationLanguages.PrimaryLanguageOverride;
                if (string.IsNullOrEmpty(lang))
                    lang = ApplicationLanguages.Languages.FirstOrDefault() ?? string.Empty;
            }
            catch (Exception)
            {
            }

            lang = lang.ToLowerInvariant();
            if (lang.StartsWith("en")) return "en";
            if (lang.StartsWith("zh-cn") || lang.StartsWith("zh-sg") || lang.Contains("hans")) return "sc";
            return "tc";
        }
    }
}
