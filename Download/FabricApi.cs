using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace TesseraLauncher.Download
{
    public class FabricVersion
    {
        public string version { get; set; } = "";
        public string loader { get; set; } = "";
    }

    public static class FabricApi
    {
        private static readonly string fabricMetaUrl = "https://meta.fabricmc.net/v2/versions/loader/";

        public static async Task<List<FabricVersion>> GetFabricVersionsAsync(string mcVersion)
        {
            using var client = new HttpClient();
            var url = fabricMetaUrl + mcVersion;
            var json = await client.GetStringAsync(url);
            var arr = JsonDocument.Parse(json).RootElement;
            var versions = new List<FabricVersion>();
            foreach (var v in arr.EnumerateArray())
            {
                versions.Add(new FabricVersion
                {
                    version = v.GetProperty("minecraftVersion").GetString() ?? "",
                    loader = v.GetProperty("loader").GetProperty("version").GetString() ?? ""
                });
            }
            return versions;
        }
    }
}
