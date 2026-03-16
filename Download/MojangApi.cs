using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace TesseraLauncher.Download
{
    public class MinecraftVersion
    {
        public string id { get; set; } = "";
        public string type { get; set; } = "";
    }

    public static class MojangApi
    {
        private static readonly string manifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";

        public static async Task<List<MinecraftVersion>> GetVanillaVersionsAsync()
        {
            using var client = new HttpClient();
            var json = await client.GetStringAsync(manifestUrl);
            using var doc = JsonDocument.Parse(json);
            var versions = new List<MinecraftVersion>();
            foreach (var v in doc.RootElement.GetProperty("versions").EnumerateArray())
            {
                versions.Add(new MinecraftVersion
                {
                    id = v.GetProperty("id").GetString() ?? "",
                    type = v.GetProperty("type").GetString() ?? ""
                });
            }
            return versions;
        }
    }
}
