using Microsoft.Windows.ApplicationModel.Resources;
using System;

#nullable enable

namespace CalendarWinUI3.Models.Utils
{
    /// <summary>代码中读取本地化字符串(Strings\*\Resources.resw)</summary>
    public static class Loc
    {
        private static ResourceLoader? _loader;

        public static string Get(string key, string fallback = "")
        {
            try
            {
                _loader ??= new ResourceLoader();
                string value = _loader.GetString(key);
                return string.IsNullOrEmpty(value) ? fallback : value;
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
