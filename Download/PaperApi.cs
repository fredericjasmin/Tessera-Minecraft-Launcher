using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace TesseraLauncher.Download
{
    public class PaperVersion
    {
        public string version { get; set; } = "";
    }

    public static class PaperApi
    {
        private static readonly string paperMetaUrl = "https://api.papermc.io/v2/projects/paper/versions";

        public static async Task<List<PaperVersion>> GetPaperVersionsAsync()
        {
            using var client = new HttpClient();
            var json = await client.GetStringAsync(paperMetaUrl);
            var doc = JsonDocument.Parse(json);
            var versions = new List<PaperVersion>();
            foreach (var v in doc.RootElement.GetProperty("versions").EnumerateArray())
            {
                versions.Add(new PaperVersion { version = v.GetString() ?? "" });
            }
            return versions;
        }
    }
}
