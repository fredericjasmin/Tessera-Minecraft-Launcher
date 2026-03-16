using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Linq;
using System.Threading;
using System.Text.Json.Serialization;
using System.IO.Compression;

namespace TesseraLauncher.Download.Vanilla
{
    public class VanillaDownloader
    {
        public class Library
        {
            public string name { get; set; } = "";
            public Downloads downloads { get; set; } = new Downloads();
            public List<Rule> rules { get; set; } = new List<Rule>();
            public Natives natives { get; set; } = new Natives();
        }
        
        public class Natives
        {
            public string windows { get; set; } = "";
        }
        
        public class Rule
        {
            public string action { get; set; } = "";
            public OS os { get; set; } = new OS();
        }
        
        public class OS
        {
            public string name { get; set; } = "";
        }
        
        public class Downloads
        {
            public Artifact artifact { get; set; } = new Artifact();
            public Classifiers classifiers { get; set; } = new Classifiers();
        }
        
        public class Classifiers
        {
            [JsonPropertyName("natives-windows")]
            public Artifact natives_windows { get; set; } = new Artifact();
        }
        public class Artifact
        {
            public string url { get; set; } = "";
            public string path { get; set; } = "";
        }
        public class AssetIndex
        {
            public string id { get; set; } = "";
            public string url { get; set; } = "";
        }
        public class AssetObject
        {
            public string hash { get; set; } = "";
            public int size { get; set; }
        }
        public class AssetIndexFile
        {
            public Dictionary<string, AssetObject> objects { get; set; } = new();
        }
        public class VersionManifest
        {
            public List<Library> libraries { get; set; } = new List<Library>();
            public AssetIndex assetIndex { get; set; } = new AssetIndex();
        }

        public static async Task<(List<string> libraryPaths, string assetIndexId)> DownloadAllAsync(string version, string baseDir, IProgress<(string message, double progress)> progress = null)
        {
            using var client = new HttpClient();
            progress?.Report(("🔍 Obteniendo información de la versión...", 5));
            
            // Paso 1: Obtener manifest de la versión
            var manifestIndex = await client.GetStringAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");
            using var doc = JsonDocument.Parse(manifestIndex);
            string manifestUrl = null;
            foreach (var v in doc.RootElement.GetProperty("versions").EnumerateArray())
            {
                if (v.GetProperty("id").GetString() == version)
                {
                    manifestUrl = v.GetProperty("url").GetString();
                    break;
                }
            }
            if (string.IsNullOrEmpty(manifestUrl))
                throw new Exception("No se encontró el manifest de la versión seleccionada.");
                
            progress?.Report(("📋 Procesando manifest...", 10));
            var manifestJson = await client.GetStringAsync(manifestUrl);
            var manifest = JsonSerializer.Deserialize<VersionManifest>(manifestJson);
            
            // Paso 2: Descargar librerías (solo las necesarias para Windows)
            progress?.Report(("📚 Descargando librerías...", 15));
            string librariesDir = Path.Combine(baseDir, "libraries");
            string nativesDir = Path.Combine(baseDir, "natives");
            Directory.CreateDirectory(librariesDir);
            Directory.CreateDirectory(nativesDir);
            var libraryPaths = new List<string>();
            
            var validLibraries = manifest.libraries.Where(lib => IsLibraryAllowed(lib)).ToList();
            int libraryCount = validLibraries.Count;
            int downloadedLibraries = 0;
            
            foreach (var lib in validLibraries)
            {
                // Descargar librería normal
                if (lib.downloads?.artifact?.url != null && !string.IsNullOrEmpty(lib.downloads.artifact.path))
                {
                    string libPath = Path.Combine(baseDir, lib.downloads.artifact.path.Replace("/", Path.DirectorySeparatorChar.ToString()));
                    Directory.CreateDirectory(Path.GetDirectoryName(libPath) ?? "");
                    
                    if (!File.Exists(libPath))
                    {
                        try
                        {
                            var bytes = await client.GetByteArrayAsync(lib.downloads.artifact.url);
                            await File.WriteAllBytesAsync(libPath, bytes);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Error descargando librería {lib.name}: {ex.Message}");
                            continue;
                        }
                    }
                    libraryPaths.Add(libPath);
                }
                
                // Descargar natives para Windows si existen
                if (lib.downloads?.classifiers?.natives_windows?.url != null)
                {
                    try
                    {
                        string nativePath = Path.Combine(nativesDir, $"{lib.name.Replace(":", "_")}_natives.jar");
                        if (!File.Exists(nativePath))
                        {
                            var nativeBytes = await client.GetByteArrayAsync(lib.downloads.classifiers.natives_windows.url);
                            await File.WriteAllBytesAsync(nativePath, nativeBytes);
                            
                            // Extraer el JAR de natives
                            using (var archive = ZipFile.OpenRead(nativePath))
                            {
                                foreach (var entry in archive.Entries)
                                {
                                    if (entry.Name.EndsWith(".dll") || entry.Name.EndsWith(".so") || entry.Name.EndsWith(".dylib"))
                                    {
                                        string destPath = Path.Combine(nativesDir, entry.Name);
                                        entry.ExtractToFile(destPath, true);
                                    }
                                }
                            }
                            File.Delete(nativePath); // Eliminar el JAR después de extraer
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error descargando natives para {lib.name}: {ex.Message}");
                    }
                }
                
                downloadedLibraries++;
                double libraryProgress = 15 + (downloadedLibraries * 30.0 / libraryCount);
                progress?.Report(($"📚 Descargando librerías ({downloadedLibraries}/{libraryCount})...", libraryProgress));
            }
            
            // Paso 3: Descargar assets index
            progress?.Report(("📁 Configurando assets...", 45));
            string assetsDir = Path.Combine(baseDir, "assets");
            Directory.CreateDirectory(assetsDir);
            string indexesDir = Path.Combine(assetsDir, "indexes");
            Directory.CreateDirectory(indexesDir);
            
            var assetIndexJson = await client.GetStringAsync(manifest.assetIndex.url);
            string assetIndexPath = Path.Combine(indexesDir, $"{manifest.assetIndex.id}.json");
            await File.WriteAllTextAsync(assetIndexPath, assetIndexJson);
            
            // Paso 4: Descargar solo los assets críticos (sonidos básicos, texturas principales)
            progress?.Report(("🎨 Descargando assets principales...", 50));
            var assetIndex = JsonSerializer.Deserialize<AssetIndexFile>(assetIndexJson);
            string objectsDir = Path.Combine(assetsDir, "objects");
            Directory.CreateDirectory(objectsDir);
            
            // Filtrar solo assets críticos para acelerar el lanzamiento
            var criticalAssets = assetIndex.objects.Where(asset => 
                asset.Key.Contains("sounds/") && asset.Key.Contains(".ogg") ||
                asset.Key.Contains("lang/") ||
                asset.Key.Contains("font/") ||
                asset.Key.Contains("textures/") && (asset.Key.Contains("block/") || asset.Key.Contains("item/")) ||
                asset.Key.Contains("models/")
            ).Take(200).ToList(); // Limitar a los 200 assets más importantes
            
            int assetCount = criticalAssets.Count;
            int downloadedAssets = 0;
            
            // Descargar assets en paralelo (pero limitado para no sobrecargar)
            var semaphore = new SemaphoreSlim(5, 5); // Máximo 5 descargas simultáneas
            var tasks = criticalAssets.Select(async asset =>
            {
                await semaphore.WaitAsync();
                try
                {
                    string hash = asset.Value.hash;
                    string subdir = hash.Substring(0, 2);
                    string assetPath = Path.Combine(objectsDir, subdir, hash);
                    Directory.CreateDirectory(Path.GetDirectoryName(assetPath) ?? "");
                    
                    if (!File.Exists(assetPath))
                    {
                        try
                        {
                            string url = $"https://resources.download.minecraft.net/{subdir}/{hash}";
                            var bytes = await client.GetByteArrayAsync(url);
                            await File.WriteAllBytesAsync(assetPath, bytes);
                        }
                        catch
                        {
                            // Si falla un asset, continuar
                        }
                    }
                    
                    Interlocked.Increment(ref downloadedAssets);
                    double assetProgress = 50 + (downloadedAssets * 40.0 / assetCount);
                    progress?.Report(($"🎨 Descargando assets ({downloadedAssets}/{assetCount})...", assetProgress));
                }
                finally
                {
                    semaphore.Release();
                }
            });
            
            await Task.WhenAll(tasks);
            progress?.Report(("✅ Descarga completada", 90));
            
            return (libraryPaths, manifest.assetIndex.id);
        }
        
        private static bool IsLibraryAllowed(Library library)
        {
            // Si no hay reglas, se permite
            if (library.rules == null || !library.rules.Any())
                return true;
                
            bool allowed = false;
            foreach (var rule in library.rules)
            {
                bool ruleMatches = true;
                
                // Verificar regla de OS
                if (rule.os != null && !string.IsNullOrEmpty(rule.os.name))
                {
                    ruleMatches = rule.os.name.ToLower() == "windows";
                }
                
                if (ruleMatches)
                {
                    allowed = rule.action == "allow";
                }
            }
            
            return allowed;
        }
    }
}
