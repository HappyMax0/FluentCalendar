using Microsoft.Windows.Widgets.Providers;
using System;
using System.Runtime.InteropServices;
using WinRT;

#nullable enable

namespace CalendarWinUI3.Widgets
{
    /// <summary>
    /// Windows 11 Widget Provider 进程外 COM 服务器注册辅助类。
    /// 对应 Package.appxmanifest 中 com:Class Id 与 WidgetProvider/Activation/CreateInstance ClassId。
    /// </summary>
    internal static class ComServerHelper
    {
        public const string WidgetProviderClsidString = "A47C8E2F-6B1D-4E93-9C4A-7D5E2F1B8A30";
        public static readonly Guid WidgetProviderClsid = Guid.Parse(WidgetProviderClsidString);

        private const uint CLSCTX_LOCAL_SERVER = 0x4;
        private const uint REGCLS_MULTIPLEUSE = 0x1;

        [ComImport]
        [ComVisible(false)]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("00000001-0000-0000-C000-000000000046")]
        internal interface IClassFactory
        {
            [PreserveSig]
            int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject);

            [PreserveSig]
            int LockServer(bool fLock);
        }

        [ComVisible(true)]
        private sealed class WidgetProviderFactory<T> : IClassFactory where T : IWidgetProvider, new()
        {
            private const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);
            private readonly Func<T> _factory;

            public WidgetProviderFactory(Func<T> factory)
            {
                _factory = factory;
            }

            public int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject)
            {
                ppvObject = IntPtr.Zero;
                if (pUnkOuter != IntPtr.Zero)
                    return CLASS_E_NOAGGREGATION;

                IntPtr providerPtr = IntPtr.Zero;
                try
                {
                    T instance = _factory();
                    providerPtr = MarshalInspectable<IWidgetProvider>.FromManaged(instance);
                    return Marshal.QueryInterface(providerPtr, in riid, out ppvObject);
                }
                catch (Exception ex)
                {
                    return Marshal.GetHRForException(ex);
                }
                finally
                {
                    if (providerPtr != IntPtr.Zero)
                        Marshal.Release(providerPtr);
                }
            }

            public int LockServer(bool fLock) => 0;
        }

        [DllImport("ole32.dll")]
        private static extern int CoRegisterClassObject(
            [MarshalAs(UnmanagedType.LPStruct)] Guid rclsid,
            [MarshalAs(UnmanagedType.IUnknown)] object pUnk,
            uint dwClsContext,
            uint flags,
            out uint lpdwRegister);

        [DllImport("ole32.dll")]
        private static extern int CoRevokeClassObject(uint dwRegister);

        private static uint _cookie;
        private static IClassFactory? _registeredFactory;

        public static bool RegisterWidgetProvider(Func<FluentCalendarWidgetProvider> factory)
        {
            if (_cookie != 0) return true;

            var classFactory = new WidgetProviderFactory<FluentCalendarWidgetProvider>(factory);
            int hr = CoRegisterClassObject(
                WidgetProviderClsid,
                classFactory,
                CLSCTX_LOCAL_SERVER,
                REGCLS_MULTIPLEUSE,
                out uint cookie);

            if (hr >= 0)
            {
                _registeredFactory = classFactory;
                _cookie = cookie;
                return true;
            }

            return false;
        }

        public static void UnregisterWidgetProvider()
        {
            if (_cookie != 0)
            {
                try
                {
                    CoRevokeClassObject(_cookie);
                }
                catch (Exception)
                {
                }

                _cookie = 0;
                _registeredFactory = null;
            }
        }
    }
}
