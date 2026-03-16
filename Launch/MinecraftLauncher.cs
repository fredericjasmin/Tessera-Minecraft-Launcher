using System;
using System.Diagnostics;
using System.IO;

namespace TesseraLauncher.Launch
{
    public static class MinecraftLauncher
    {
        public static void LaunchVanilla(string nickname, string javaPath, string minecraftJarPath, string workingDir, string classpath, string version, string assetIndexId)
        {
            // Directorio de juego y assets
            string gameDir = System.IO.Path.Combine(workingDir, ".minecraft");
            string assetsDir = System.IO.Path.Combine(workingDir, "assets");
            string uuid = Guid.NewGuid().ToString("N");
            string accessToken = "0";
            string userType = "legacy";
            
            // Argumentos actualizados para versiones modernas de Minecraft
            string args = $"-Xmx4G -Xms1G " +
                         $"-Djava.library.path=\"{System.IO.Path.Combine(workingDir, "natives")}\" " +
                         $"-cp \"{classpath}\" " +
                         $"net.minecraft.client.main.Main " +
                         $"--username \"{nickname}\" " +
                         $"--version \"{version}\" " +
                         $"--gameDir \"{gameDir}\" " +
                         $"--assetsDir \"{assetsDir}\" " +
                         $"--assetIndex \"{assetIndexId}\" " +
                         $"--uuid \"{uuid}\" " +
                         $"--accessToken \"{accessToken}\" " +
                         $"--userType \"{userType}\" " +
                         $"--versionType \"release\" " +
                         $"--width 1280 " +
                         $"--height 720";
            
            Directory.CreateDirectory(gameDir);
            Directory.CreateDirectory(assetsDir);
            Directory.CreateDirectory(System.IO.Path.Combine(workingDir, "natives"));
            
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = javaPath,
                    Arguments = args,
                    WorkingDirectory = gameDir, // Cambiar working directory al gameDir
                    UseShellExecute = false,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                }
            };
            
            // Lanzar sin esperar y sin mostrar consola
            process.Start();
        }

        // Intenta detectar la versión desde el nombre del jar
        private static string DetectVersionFromJar(string jarPath)
        {
            var name = Path.GetFileNameWithoutExtension(jarPath);
            if (name.StartsWith("minecraft_"))
                return name.Substring("minecraft_".Length);
            if (name.StartsWith("forge_"))
                return name.Substring("forge_".Length);
            if (name.StartsWith("fabric_"))
                return name.Substring("fabric_".Length);
            if (name.StartsWith("paper_"))
                return name.Substring("paper_".Length);
            if (name.StartsWith("optifine_"))
                return name.Substring("optifine_".Length);
            return "1.20.1";
        }
    }
}
