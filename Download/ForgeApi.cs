using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace TesseraLauncher.Download
{
    public class ForgeVersion
    {
        public string version { get; set; } = "";
        public string mcversion { get; set; } = "";
        public string type { get; set; } = "";
        public string url { get; set; } = "";
    }

    public static class ForgeApi
    {
        private static readonly string forgeMetaUrl = "https://bmclapi2.bangbang93.com/forge/minecraft/";

        public static async Task<List<ForgeVersion>> GetForgeVersionsAsync(string mcVersion)
        {
            using var client = new HttpClient();
            var url = forgeMetaUrl + mcVersion;
            var json = await client.GetStringAsync(url);
            var versions = JsonSerializer.Deserialize<List<ForgeVersion>>(json) ?? new List<ForgeVersion>();
            return versions;
        }
    }
}
