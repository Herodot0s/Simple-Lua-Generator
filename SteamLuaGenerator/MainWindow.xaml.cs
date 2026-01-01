using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
// Add this for the Folder Picker
using Microsoft.Win32;

namespace SteamLuaGenerator
{
    public partial class MainWindow : Window
    {
        private readonly HttpClient _httpClient = new HttpClient();
        private string _installPath = "";
        private const string ConfigFile = "install_path.txt";

        public MainWindow()
        {
            InitializeComponent();
            LoadConfig();
        }

        private void LoadConfig()
        {
            // Check if we already know where SteamTools is
            if (File.Exists(ConfigFile))
            {
                _installPath = File.ReadAllText(ConfigFile).Trim();
                if (Directory.Exists(_installPath))
                {
                    PathStatus.Text = $"Install Path: {_installPath}";
                    return;
                }
            }
            PathStatus.Text = "Install Path: Not Set (Will ask on first run)";
            _installPath = "";
        }

        private void ResetPath_Click(object sender, RoutedEventArgs e)
        {
            if (File.Exists(ConfigFile)) File.Delete(ConfigFile);
            _installPath = "";
            PathStatus.Text = "Install Path: Not Set";
            MessageBox.Show("Path reset. Click Generate to select a new folder.", "Reset", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void GenerateBtn_Click(object sender, RoutedEventArgs e)
        {
            string appIdStr = AppIdInput.Text.Trim();
            if (string.IsNullOrEmpty(appIdStr) || !int.TryParse(appIdStr, out int appId))
            {
                OutputBox.Text += "> Error: Invalid App ID\n";
                return;
            }

            // 1. If path is missing, ask user to Find SteamTools FOLDER
            if (string.IsNullOrEmpty(_installPath))
            {
                var dialog = new OpenFolderDialog
                {
                    Title = "Select your SteamTools 'Lua' or 'Scripts' folder",
                    Multiselect = false
                };

                if (dialog.ShowDialog() == true)
                {
                    _installPath = dialog.FolderName;
                    File.WriteAllText(ConfigFile, _installPath); // Save for next time
                    PathStatus.Text = $"Install Path: {_installPath}";
                }
                else
                {
                    return; // User cancelled
                }
            }

            GenerateBtn.IsEnabled = false;
            OutputBox.Text = "> Fetching info...\n";

            try
            {
                // 2. Fetch Info & Build Script
                string gameName = await FetchGameNameAsync(appIdStr);
                string luaScript = BuildLuaScript(appId, gameName);

                // 3. Save directly to the folder
                string fileName = $"{appId}.lua";
                string fullPath = Path.Combine(_installPath, fileName);

                await File.WriteAllTextAsync(fullPath, luaScript);

                OutputBox.Text += $"> Generated: {gameName}\n";
                OutputBox.Text += $"> INSTALLED TO: {fullPath}\n";
                OutputBox.Text += "> Done.\n\n";
            }
            catch (Exception ex)
            {
                OutputBox.Text += $"> Error: {ex.Message}\n";
            }
            finally
            {
                GenerateBtn.IsEnabled = true;
            }
        }

        // --- Same Helper Methods as before ---

        private async Task<string> FetchGameNameAsync(string appId)
        {
            try
            {
                string url = $"https://store.steampowered.com/api/appdetails?appids={appId}";
                var response = await _httpClient.GetStringAsync(url);
                using (JsonDocument doc = JsonDocument.Parse(response))
                {
                    var root = doc.RootElement;
                    if (root.TryGetProperty(appId, out var appData))
                    {
                        if (appData.TryGetProperty("success", out var success) && success.GetBoolean())
                        {
                            return appData.GetProperty("data").GetProperty("name").GetString();
                        }
                    }
                }
            }
            catch { }
            return "Unknown Game";
        }

        private string BuildLuaScript(int appId, string gameName)
        {
            StringBuilder sb = new StringBuilder();
            string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm") + " UTC";

            string mainKey = GenerateRandomHex(64);
            string depotKey = GenerateRandomHex(64);
            int depotId = appId + 1;

            sb.AppendLine($"-- {gameName}");
            sb.AppendLine($"-- AppID {appId} | Generated on {timestamp} | openlua.cloud");
            sb.AppendLine($"-- Note: This game supports Steam Workshop content");
            sb.AppendLine();
            sb.AppendLine("-- Main Application");
            sb.AppendLine($"addappid({appId}, 1, \"{mainKey}\")");
            sb.AppendLine();
            sb.AppendLine("-- Content Depots (1)");
            sb.AppendLine($"addappid({depotId}, 1, \"{depotKey}\") -- {gameName} - Content");

            return sb.ToString();
        }

        private string GenerateRandomHex(int length)
        {
            byte[] buffer = new byte[length / 2];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(buffer);
            }
            return BitConverter.ToString(buffer).Replace("-", "").ToLower();
        }
    }
}