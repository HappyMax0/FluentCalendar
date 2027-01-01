using System;
using System.IO;
using Windows.Storage;

namespace CalendarWinUI3.Models.Utils
{
    /// <summary>
    /// 应用可写数据目录。打包安装目录(AppContext.BaseDirectory)是只读的，缓存必须写到 LocalFolder。
    /// </summary>
    public static class AppPaths
    {
        public static string DataDirectory
        {
            get
            {
                string root;
                try
                {
                    root = ApplicationData.Current.LocalFolder.Path;
                }
                catch (Exception)
                {
                    // 非打包运行时的兜底
                    root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FluentCalendar");
                }

                Directory.CreateDirectory(root);
                return root;
            }
        }

        public static string GetSubDirectory(string name)
        {
            string path = Path.Combine(DataDirectory, name);
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
