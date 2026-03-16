using System;
using Microsoft.Win32;

namespace TesseraLauncher.Java
{
    public static class JavaChecker
    {
        public static bool IsJavaInstalled()
        {
            // Busca Java en el registro de Windows
            string[] registryKeys = new string[]
            {
                @"HKEY_LOCAL_MACHINE\SOFTWARE\JavaSoft\Java Runtime Environment",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\JavaSoft\Java Runtime Environment"
            };
            foreach (var key in registryKeys)
            {
                var currentVersion = Registry.GetValue(key, "CurrentVersion", null) as string;
                if (!string.IsNullOrEmpty(currentVersion))
                {
                    var javaHome = Registry.GetValue($"{key}\\{currentVersion}", "JavaHome", null) as string;
                    if (!string.IsNullOrEmpty(javaHome))
                        return true;
                }
            }
            // Alternativamente, busca java.exe en el PATH
            var path = Environment.GetEnvironmentVariable("PATH");
            if (path != null && path.ToLower().Contains("java"))
                return true;
            return false;
        }
    }
}
