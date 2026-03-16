using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TesseraLauncher.Download
{
    public class OptiFineVersion
    {
        public string version { get; set; } = "";
        public string mcversion { get; set; } = "";
        public string url { get; set; } = "";
    }

    public static class OptiFineApi
    {
        private static readonly string optifineDownloadsUrl = "https://bmclapi2.bangbang93.com/optifine/versionList";

        public static async Task<List<OptiFineVersion>> GetOptiFineVersionsAsync(string mcVersion)
        {
            using var client = new HttpClient();
            var json = await client.GetStringAsync(optifineDownloadsUrl);
            var versions = new List<OptiFineVersion>();
            var matches = Regex.Matches(json, $"{mcVersion}_[A-Z0-9]+", RegexOptions.IgnoreCase);
            foreach (Match match in matches)
            {
                versions.Add(new OptiFineVersion { version = match.Value, mcversion = mcVersion });
            }
            return versions;
        }
    }
}
