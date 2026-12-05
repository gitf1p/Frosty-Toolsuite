using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;

namespace Frosty.Controls
{
    public static class FrostyWine
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string moduleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr module, string procName);

        public static bool IsWine { get; } = Detect();

        private static bool Detect()
        {
            IntPtr ntdll = GetModuleHandle("ntdll.dll");
            return ntdll != IntPtr.Zero && GetProcAddress(ntdll, "wine_get_version") != IntPtr.Zero;
        }

        /// <summary>
        /// Under Wine, render the WPF UI in software. Set FROSTY_HW_RENDER=1 to keep
        /// hardware rendering. The Direct3D 11 viewport has its own device and is not affected.
        /// </summary>
        public static void ApplyRenderSettings()
        {
            if (IsWine && Environment.GetEnvironmentVariable("FROSTY_HW_RENDER") != "1")
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        }
    }
}
