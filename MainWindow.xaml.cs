using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Threading.Tasks;
using System.Net.Http;
using System.Text.Json;
using System.Diagnostics;
using System.ComponentModel;
using System.Linq;
using System.IO;
using System.Windows.Media.Animation;
using IOPath = System.IO.Path;

namespace TesseraLauncher;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly HttpClient httpClient = new HttpClient();
    private CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    // Métodos para la barra de título personalizada
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
        {
            DragMove();
        }
        else if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        // Animación de cierre suave
        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
        fadeOut.Completed += (s, e) => Application.Current.Shutdown();
        BeginAnimation(OpacityProperty, fadeOut);
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            // Animación de entrada
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500));
            BeginAnimation(OpacityProperty, fadeIn);
            
            await InicializarLauncher();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error al inicializar el launcher:\n{ex.Message}\n\nStack trace:\n{ex.StackTrace}", 
                          "Error de inicialización", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task ActualizarProgreso(string mensaje, double porcentaje = 0)
    {
        try
        {
            await Dispatcher.InvokeAsync(() =>
            {
                if (StatusTextBlock != null)
                    StatusTextBlock.Text = mensaje;
                    
                // Actualizar la barra de progreso personalizada
                if (DownloadProgressBar != null && DownloadProgressBar.Parent is Border progressContainer)
                {
                    var maxWidth = progressContainer.ActualWidth;
                    if (maxWidth > 0)
                    {
                        DownloadProgressBar.Width = (porcentaje / 100.0) * maxWidth;
                    }
                }
                
                // Actualizar el porcentaje
                if (ProgressPercentage != null)
                    ProgressPercentage.Text = $"{porcentaje:F0}%";
            });
            await Task.Delay(50); // Pequeña pausa para que se vea el progreso
        }
        catch (Exception ex)
        {
            // Si falla el dispatcher, intentar directamente
            if (StatusTextBlock != null)
                StatusTextBlock.Text = $"Error UI: {ex.Message}";
        }
    }

    private async Task InicializarLauncher()
    {
        try
        {
            await ActualizarProgreso("🔍 Verificando Java...", 10);
            VerificarJava();

            await ActualizarProgreso("⚙️ Inicializando tipos y versiones...", 30);
            await InicializarTiposYVersiones();

            await ActualizarProgreso("📂 Listando versiones instaladas...", 60);
            ListarVersionesInstaladas();

            await ActualizarProgreso("✅ Launcher listo para usar", 100);
            await Task.Delay(1000);
            StatusTextBlock.Text = "Listo para jugar 🎮";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"❌ Error: {ex.Message}";
            System.Windows.MessageBox.Show($"Error al inicializar el launcher:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
    private void ListarVersionesInstaladas()
    {
        try
        {
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            var jars = Directory.GetFiles(dir, "*.jar")
                              .Select(f => new { 
                                  FullPath = f, 
                                  Name = IOPath.GetFileNameWithoutExtension(f),
                                  Size = new FileInfo(f).Length / (1024 * 1024) // MB
                              })
                              .ToList();
            
            InstalledListBox.Items.Clear();
            foreach (var jar in jars)
            {
                InstalledListBox.Items.Add($"{jar.Name} ({jar.Size} MB)");
            }
            
            if (jars.Any())
            {
                if (StatusTextBlock != null)
                    StatusTextBlock.Text = $"📂 {jars.Count} versiones instaladas";
            }
        }
        catch (Exception ex)
        {
            if (StatusTextBlock != null)
                StatusTextBlock.Text = $"❌ Error al listar versiones: {ex.Message}";
        }
    }

    private async Task InicializarTiposYVersiones()
    {
        try
        {
            // Limpiar items actuales y agregar opciones
            TypeComboBox.Items.Clear();
            var tipos = new string[]
            {
                "Vanilla",
                "Forge",
                "Fabric",
                "OptiFine"
            };
            
            foreach (var tipo in tipos)
            {
                TypeComboBox.Items.Add(tipo);
            }
            TypeComboBox.SelectedIndex = 0;
            
            VersionComboBox.Items.Clear();
            VersionComboBox.Items.Add("🔄 Cargando...");
            VersionComboBox.SelectedIndex = 0;
            
            TypeComboBox.SelectionChanged += async (s, e) => await CargarVersionesAsync();
            await CargarVersionesAsync();
        }
        catch (Exception ex)
        {
            if (StatusTextBlock != null)
                StatusTextBlock.Text = $"❌ Error al inicializar: {ex.Message}";
        }
    }

    private async Task CargarVersionesAsync()
    {
        string tipo = TypeComboBox.SelectedItem as string ?? "Vanilla";
        
        try
        {
            await ActualizarProgreso($"🔄 Cargando versiones de {tipo}...", 20);
            
            VersionComboBox.Items.Clear();
            
            switch (tipo)
            {
                case "Vanilla":
                    var versions = await Download.MojangApi.GetVanillaVersionsAsync();
                    // Filtrar solo releases estables (no snapshots, betas, alphas)
                    var releases = versions.Where(v => v.type == "release" && 
                                                       !v.id.Contains("pre") && 
                                                       !v.id.Contains("rc") && 
                                                       !v.id.Contains("snapshot") &&
                                                       !v.id.Contains("w") && // snapshots semanales
                                                       !v.id.Contains("alpha") &&
                                                       !v.id.Contains("beta"))
                                            .Take(20) // Solo las 20 versiones más recientes
                                            .ToList();
                    foreach (var version in releases.Select(v => v.id))
                    {
                        VersionComboBox.Items.Add(version);
                    }
                    if (releases.Any())
                        VersionComboBox.SelectedIndex = 0;
                    break;

                case "Forge":
                    var vanillaVersions = await Download.MojangApi.GetVanillaVersionsAsync();
                    var popularVersions = new string[] { "1.21.1", "1.20.1", "1.19.2", "1.18.2", "1.16.5", "1.12.2" };
                    
                    foreach (var version in popularVersions)
                    {
                        if (vanillaVersions.Any(v => v.id == version && v.type == "release"))
                        {
                            VersionComboBox.Items.Add(version);
                        }
                    }
                    if (VersionComboBox.Items.Count > 0)
                        VersionComboBox.SelectedIndex = 0;
                    break;

                case "Fabric":
                    var vanillaVersionsFabric = new string[] { "1.21.1", "1.20.1", "1.19.2", "1.18.2", "1.17.1", "1.16.5" };
                    
                    foreach (var version in vanillaVersionsFabric)
                    {
                        VersionComboBox.Items.Add(version);
                    }
                    if (VersionComboBox.Items.Count > 0)
                        VersionComboBox.SelectedIndex = 0;
                    break;

                case "OptiFine":
                    var vanillaVersionsOptiFine = await Download.MojangApi.GetVanillaVersionsAsync();
                    string mcVersionOptiFine = vanillaVersionsOptiFine.FirstOrDefault()?.id ?? "1.20.1";
                    var optifineVersions = await Download.OptiFineApi.GetOptiFineVersionsAsync(mcVersionOptiFine);
                    foreach (var version in optifineVersions.Select(o => o.version))
                    {
                        VersionComboBox.Items.Add(version);
                    }
                    if (optifineVersions.Any())
                        VersionComboBox.SelectedIndex = 0;
                    break;

                default:
                    VersionComboBox.Items.Add("⚠️ No implementado");
                    VersionComboBox.SelectedIndex = 0;
                    break;
            }
        }
        catch (Exception ex)
        {
            VersionComboBox.Items.Clear();
            VersionComboBox.Items.Add($"❌ Error: {ex.Message}");
            VersionComboBox.SelectedIndex = 0;
            if (StatusTextBlock != null)
                StatusTextBlock.Text = $"❌ Error cargando versiones: {ex.Message}";
        }
    }

    private async void LaunchButton_Click(object sender, RoutedEventArgs e)
    {
        await ProcesarDescargaYLanzamiento();
    }

    private async Task ProcesarDescargaYLanzamiento()
    {
        try
        {
            string nickname = NicknameTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(nickname))
            {
                MessageBox.Show("🎮 Por favor, ingresa tu nickname para jugar.", "Nickname requerido", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string tipo = TypeComboBox.SelectedItem as string ?? "Vanilla";
            string version = VersionComboBox.SelectedItem as string ?? "";
            
            if (string.IsNullOrWhiteSpace(version) || version.Contains("Error") || version.Contains("Cargando"))
            {
                MessageBox.Show("⚠️ Por favor, selecciona una versión válida.", "Versión requerida", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Cancelar descarga anterior si existe
            cancellationTokenSource?.Cancel();
            cancellationTokenSource = new CancellationTokenSource();

            await ActualizarProgreso("Iniciando descarga...", 0);
            
            string workingDir = AppDomain.CurrentDomain.BaseDirectory;
            string javaPath = "java";

            switch (tipo)
            {
                case "Vanilla":
                    await DescargarVanilla(version, nickname, javaPath, workingDir);
                    break;
                case "Forge":
                    await DescargarForge(version, nickname, javaPath, workingDir);
                    break;
                case "Fabric":
                    await DescargarFabric(version, nickname, javaPath, workingDir);
                    break;
                case "OptiFine":
                    await DescargarOptiFine(version, nickname, javaPath, workingDir);
                    break;
                default:
                    MessageBox.Show($"🚧 La descarga automática para '{tipo}' aún no está implementada.", 
                        "No implementado", MessageBoxButton.OK, MessageBoxImage.Information);
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            await ActualizarProgreso("⏹️ Descarga cancelada", 0);
        }
        catch (Exception ex)
        {
            await ActualizarProgreso($"❌ Error: {ex.Message}", 0);
            MessageBox.Show($"❌ Error durante el proceso: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            await Task.Delay(2000);
            await ActualizarProgreso("Listo para jugar", 100);
        }
    }
            
    private async Task DescargarVanilla(string version, string nickname, string javaPath, string workingDir)
    {
        string jarPath = IOPath.Combine(workingDir, $"minecraft_{version}.jar");
        
        try
        {
            if (!File.Exists(jarPath))
            {
                await ActualizarProgreso($"🔄 Descargando Minecraft Vanilla {version}...", 5);
                
                // Paso 1: Obtener el manifest de la versión
                var manifestIndex = await httpClient.GetStringAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");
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

                await ActualizarProgreso("📋 Obteniendo información de la versión...", 15);
                
                // Paso 2: Obtener el manifest de la versión específica
                var manifestJson = await httpClient.GetStringAsync(manifestUrl);
                using var manifestDoc = JsonDocument.Parse(manifestJson);
                var clientJarUrl = manifestDoc.RootElement.GetProperty("downloads").GetProperty("client").GetProperty("url").GetString();

                await ActualizarProgreso("⬇️ Descargando cliente...", 25);
                
                // Paso 3: Descargar el client.jar con progreso
                using var response = await httpClient.GetAsync(clientJarUrl, HttpCompletionOption.ResponseHeadersRead, cancellationTokenSource.Token);
                response.EnsureSuccessStatusCode();
                
                var totalBytes = response.Content.Headers.ContentLength ?? 1;
                using var stream = await response.Content.ReadAsStreamAsync();
                using var fs = File.Create(jarPath);
                
                var buffer = new byte[81920];
                int bytesRead;
                long totalBytesRead = 0;
                
                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationTokenSource.Token)) > 0)
                {
                    await fs.WriteAsync(buffer, 0, bytesRead, cancellationTokenSource.Token);
                    totalBytesRead += bytesRead;
                    
                    double progressPercentage = 25 + (totalBytesRead * 40.0 / totalBytes); // 25-65%
                    await ActualizarProgreso($"⬇️ Descargando cliente... {progressPercentage:F0}%", progressPercentage);
                }
            }

            await ActualizarProgreso("📚 Descargando librerías y assets...", 70);
            
            // Descargar librerías y assets usando VanillaDownloader con progreso
            var progressReporter = new Progress<(string message, double progress)>(update =>
            {
                _ = Dispatcher.InvokeAsync(async () =>
                {
                    await ActualizarProgreso(update.message, update.progress);
                });
            });
            
            var (libraryPaths, assetIndexId) = await Download.Vanilla.VanillaDownloader.DownloadAllAsync(version, workingDir, progressReporter);
            
            await ActualizarProgreso("✅ Descarga completa. Iniciando Minecraft...", 95);
            
            // Actualizar lista de versiones instaladas
            ListarVersionesInstaladas();
            
            // Construir classpath y lanzar
            var classpath = string.Join(IOPath.PathSeparator.ToString(), libraryPaths) + IOPath.PathSeparator + jarPath;
            Launch.MinecraftLauncher.LaunchVanilla(nickname, javaPath, jarPath, workingDir, classpath, version, assetIndexId);
            
            await ActualizarProgreso("🎮 Minecraft iniciado correctamente!", 100);
        }
        catch (Exception ex)
        {
            await ActualizarProgreso($"❌ Error al descargar Vanilla: {ex.Message}", 0);
            throw;
        }
    }
    private async Task DescargarForge(string version, string nickname, string javaPath, string workingDir)
    {
        string jarPath = IOPath.Combine(workingDir, $"forge_{version}.jar");
        
        try
        {
            if (!File.Exists(jarPath))
            {
                await ActualizarProgreso($"🔨 Descargando Forge para {version}...", 10);
                
                // URLs directas para versiones populares de Forge
                var forgeUrls = new Dictionary<string, string>
                {
                    ["1.21.1"] = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.21.1-52.0.17/forge-1.21.1-52.0.17-installer.jar",
                    ["1.20.1"] = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.20.1-47.3.0/forge-1.20.1-47.3.0-installer.jar",
                    ["1.19.2"] = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.19.2-43.3.13/forge-1.19.2-43.3.13-installer.jar",
                    ["1.18.2"] = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.18.2-40.2.21/forge-1.18.2-40.2.21-installer.jar",
                    ["1.16.5"] = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.16.5-36.2.42/forge-1.16.5-36.2.42-installer.jar",
                    ["1.12.2"] = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.12.2-14.23.5.2860/forge-1.12.2-14.23.5.2860-installer.jar"
                };

                if (!forgeUrls.ContainsKey(version))
                    throw new Exception($"Versión de Forge {version} no soportada. Versiones disponibles: {string.Join(", ", forgeUrls.Keys)}");

                string url = forgeUrls[version];
                
                using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationTokenSource.Token);
                response.EnsureSuccessStatusCode();
                
                var totalBytes = response.Content.Headers.ContentLength ?? 1;
                using var stream = await response.Content.ReadAsStreamAsync();
                using var fs = File.Create(jarPath);
                
                var buffer = new byte[81920];
                int bytesRead;
                long totalBytesRead = 0;
                
                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationTokenSource.Token)) > 0)
                {
                    await fs.WriteAsync(buffer, 0, bytesRead, cancellationTokenSource.Token);
                    totalBytesRead += bytesRead;
                    
                    double progressPercentage = 10 + (totalBytesRead * 80.0 / totalBytes);
                    await ActualizarProgreso($"🔨 Descargando Forge... {progressPercentage:F0}%", progressPercentage);
                }
            }

            await ActualizarProgreso("✅ Forge descargado. Iniciando...", 95);
            ListarVersionesInstaladas();
            
            Launch.MinecraftLauncher.LaunchVanilla(nickname, javaPath, jarPath, workingDir, jarPath, version, version);
            await ActualizarProgreso("🎮 Forge iniciado correctamente!", 100);
        }
        catch (Exception ex)
        {
            await ActualizarProgreso($"❌ Error al descargar Forge: {ex.Message}", 0);
            throw;
        }
    }

    private async Task DescargarFabric(string version, string nickname, string javaPath, string workingDir)
    {
        string jarPath = IOPath.Combine(workingDir, $"fabric_{version}.jar");
        
        try
        {
            if (!File.Exists(jarPath))
            {
                await ActualizarProgreso($"🧵 Descargando Fabric para {version}...", 10);
                
                // URLs directas para Fabric Loader
                string loaderVersion = "0.15.11"; // Versión estable del loader
                string url = $"https://meta.fabricmc.net/v2/versions/loader/{version}/{loaderVersion}/1.0.0/server/jar";
                
                try
                {
                    var bytes = await httpClient.GetByteArrayAsync(url);
                    await File.WriteAllBytesAsync(jarPath, bytes, cancellationTokenSource.Token);
                    await ActualizarProgreso("🧵 Fabric descargado", 90);
                }
                catch
                {
                    // Si falla, crear un JAR de placeholder para indicar que Fabric requiere instalación manual
                    await File.WriteAllTextAsync(jarPath + ".txt", 
                        $"Fabric {version} requiere descarga manual desde https://fabricmc.net/use/installer/");
                    throw new Exception($"Fabric {version} requiere instalación manual. Ve a https://fabricmc.net/use/installer/");
                }
            }

            await ActualizarProgreso("✅ Fabric listo. Iniciando...", 95);
            ListarVersionesInstaladas();
            
            Launch.MinecraftLauncher.LaunchVanilla(nickname, javaPath, jarPath, workingDir, jarPath, version, version);
            await ActualizarProgreso("🎮 Fabric iniciado correctamente!", 100);
        }
        catch (Exception ex)
        {
            await ActualizarProgreso($"❌ Error al descargar Fabric: {ex.Message}", 0);
            throw;
        }
    }

    private async Task DescargarOptiFine(string version, string nickname, string javaPath, string workingDir)
    {
        await ActualizarProgreso("⚠️ OptiFine requiere descarga manual", 50);
        
        MessageBox.Show("🔧 OptiFine requiere descarga manual por restricciones de su sitio web.\n\n" +
                       "1. Ve a https://optifine.net/downloads\n" +
                       "2. Descarga la versión deseada\n" +
                       "3. Coloca el archivo .jar en la carpeta del launcher\n" +
                       "4. Úsalo desde 'Versiones Instaladas'", 
                       "Descarga manual requerida", 
                       MessageBoxButton.OK, MessageBoxImage.Information);
        
        Process.Start(new ProcessStartInfo
        {
            FileName = "https://optifine.net/downloads",
            UseShellExecute = true
        });
        
        await ActualizarProgreso("🌐 Página de OptiFine abierta", 100);
    }

    private async void LaunchInstalledButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string nickname = NicknameTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(nickname))
            {
                MessageBox.Show("🎮 Por favor, ingresa tu nickname para jugar.", "Nickname requerido", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var selectedItem = InstalledListBox.SelectedItem as string;
            if (string.IsNullOrEmpty(selectedItem))
            {
                MessageBox.Show("📂 Selecciona una versión instalada para lanzar.", "Versión requerida", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Extraer el nombre del archivo del display item
            var fileName = selectedItem.Split('(')[0].Trim() + ".jar";
            var fullPath = IOPath.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
            
            if (!File.Exists(fullPath))
            {
                MessageBox.Show("❌ El archivo seleccionado no existe.", "Archivo no encontrado", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            await ActualizarProgreso($"🚀 Iniciando {fileName}...", 50);
            
            string javaPath = "java";
            string workingDir = AppDomain.CurrentDomain.BaseDirectory;
            
            Launch.MinecraftLauncher.LaunchVanilla(nickname, javaPath, fullPath, workingDir, fullPath, "1.20.1", "1.20.1");
            
            await ActualizarProgreso("🎮 Juego iniciado correctamente!", 100);
            await Task.Delay(2000);
            DownloadProgressBar.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            await ActualizarProgreso($"❌ Error al lanzar: {ex.Message}", 0);
            MessageBox.Show($"❌ Error al lanzar el juego: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ClearCacheButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var result = MessageBox.Show("🗑️ ¿Estás seguro de que quieres limpiar la caché?\n\n" +
                                       "Esto eliminará archivos temporales y liberará espacio en disco.",
                                       "Confirmar limpieza de caché", 
                                       MessageBoxButton.YesNo, MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                await ActualizarProgreso("🧹 Limpiando caché...", 25);
                
                var tempDir = IOPath.GetTempPath();
                var cacheDirectories = new[]
                {
                    IOPath.Combine(tempDir, "minecraft"),
                    IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "logs"),
                    IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "crash-reports")
                };

                int progress = 25;
                foreach (var dir in cacheDirectories)
                {
                    if (Directory.Exists(dir))
                    {
                        try
                        {
                            Directory.Delete(dir, true);
                            progress += 25;
                            await ActualizarProgreso($"🧹 Limpiando {IOPath.GetFileName(dir)}...", progress);
                        }
                        catch
                        {
                            // Ignorar errores de archivos en uso
                        }
                    }
                }

                await ActualizarProgreso("✅ Caché limpiada correctamente", 100);
                await Task.Delay(2000);
                DownloadProgressBar.Visibility = Visibility.Collapsed;
                
                MessageBox.Show("✅ Caché limpiada correctamente.", "Limpieza completa", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            await ActualizarProgreso($"❌ Error al limpiar caché: {ex.Message}", 0);
            MessageBox.Show($"❌ Error al limpiar la caché: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string workingDir = AppDomain.CurrentDomain.BaseDirectory;
            Process.Start(new ProcessStartInfo
            {
                FileName = workingDir,
                UseShellExecute = true
            });
            StatusTextBlock.Text = "📂 Carpeta del launcher abierta";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"❌ Error al abrir carpeta: {ex.Message}";
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("⚙️ Configuración próximamente disponible.\n\n" +
                       "Funciones planeadas:\n" +
                       "• Configuración de Java\n" +
                       "• Gestión de memoria\n" +
                       "• Perfiles de usuario\n" +
                       "• Configuración de descarga", 
                       "Configuración", 
                       MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RefreshListButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ListarVersionesInstaladas();
            StatusTextBlock.Text = "🔄 Lista actualizada";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"❌ Error al actualizar: {ex.Message}";
        }
    }

    private void DeleteVersionButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selectedItem = InstalledListBox.SelectedItem as string;
            if (string.IsNullOrEmpty(selectedItem))
            {
                MessageBox.Show("📂 Selecciona una versión para eliminar.", "Versión requerida", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show($"🗑️ ¿Estás seguro de que quieres eliminar '{selectedItem}'?\n\nEsta acción no se puede deshacer.", 
                                       "Confirmar eliminación", 
                                       MessageBoxButton.YesNo, MessageBoxImage.Warning);
            
            if (result == MessageBoxResult.Yes)
            {
                // Extraer el nombre del archivo del display item
                var fileName = selectedItem.Split('(')[0].Trim() + ".jar";
                var fullPath = IOPath.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
                
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    ListarVersionesInstaladas(); // Actualizar la lista
                    StatusTextBlock.Text = $"🗑️ Versión '{fileName}' eliminada correctamente";
                    MessageBox.Show($"✅ Versión eliminada correctamente.", "Eliminación exitosa", 
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("❌ El archivo no existe.", "Error", 
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"❌ Error al eliminar: {ex.Message}";
            MessageBox.Show($"❌ Error al eliminar la versión: {ex.Message}", "Error", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void VerificarJava()
    {
        try
        {
            if (!Java.JavaChecker.IsJavaInstalled())
            {
                var result = MessageBox.Show(
                    "☕ No se ha detectado Java en tu sistema.\n\n" +
                    "Minecraft requiere Java para funcionar correctamente.\n" +
                    "¿Deseas descargarlo ahora?",
                    "Java no encontrado",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );
                
                if (result == MessageBoxResult.Yes)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "https://adoptium.net/es-ES/",
                        UseShellExecute = true
                    });
                }
            }
            else
            {
                if (JavaStatusText != null)
                    JavaStatusText.Text = "Detectado";
                if (StatusTextBlock != null)
                    StatusTextBlock.Text = "☕ Java detectado correctamente";
            }
        }
        catch (Exception ex)
        {
            if (StatusTextBlock != null)
                StatusTextBlock.Text = $"⚠️ Error al verificar Java: {ex.Message}";
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        try
        {
            cancellationTokenSource?.Cancel();
            httpClient?.Dispose();
        }
        catch
        {
            // Ignorar errores al cerrar
        }
        base.OnClosing(e);
    }
}