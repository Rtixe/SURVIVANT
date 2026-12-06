using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SURVIVANT.Launcher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm());
    }
}

internal sealed class LauncherForm : Form
{
    private const string Repo = "Rtixe/SURVIVANT";
    private readonly string _root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SURVIVANT");
    private readonly string _downloads = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    private readonly string _settingsPath;
    private readonly TextBox _token = new() { Width = 390, UseSystemPasswordChar = true };
    private readonly Label _status = new() { AutoSize = false, Width = 520, Height = 90 };
    private readonly Button _start = new() { Text = "Rechercher et lancer SURVIVANT", Width = 230, Height = 34 };
    private readonly Button _save = new() { Text = "Enregistrer le jeton GitHub", Width = 190, Height = 30 };
    private readonly HttpClient _http = new();

    public LauncherForm()
    {
        _settingsPath = Path.Combine(_root, "Configuration", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
        Directory.CreateDirectory(Path.Combine(_root, "Versions"));
        Text = "SURVIVANT — Lanceur";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        ClientSize = new Size(570, 330);
        BackColor = Color.FromArgb(25, 25, 29);
        ForeColor = Color.Gainsboro;
        Font = new Font("Segoe UI", 9F);

        var title = new Label
        {
            Text = "SURVIVANT",
            Font = new Font("Segoe UI Semibold", 23F, FontStyle.Bold),
            ForeColor = Color.FromArgb(224, 190, 112),
            AutoSize = true,
            Location = new Point(24, 18)
        };
        var intro = new Label
        {
            Text = "Le lanceur compare automatiquement GitHub et les archives SURVIVANTvgN.zip présentes dans Téléchargements.",
            Location = new Point(27, 70),
            Size = new Size(515, 42)
        };
        var tokenLabel = new Label
        {
            Text = "Jeton GitHub (accès en lecture au dépôt privé Rtixe/SURVIVANT) :",
            Location = new Point(27, 125),
            AutoSize = true
        };
        _token.Location = new Point(27, 150);
        _save.Location = new Point(27, 188);
        _start.Location = new Point(27, 230);
        _status.Location = new Point(27, 275);
        _status.ForeColor = Color.FromArgb(220, 205, 170);
        _status.Text = "Au premier lancement, colle un jeton GitHub à accès Contents: Read-only.";
        var help = new LinkLabel
        {
            Text = "Créer un jeton GitHub (accès limité au dépôt)",
            LinkColor = Color.LightSkyBlue,
            ActiveLinkColor = Color.LightBlue,
            Location = new Point(230, 194),
            AutoSize = true
        };
        help.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(
            "https://github.com/settings/personal-access-tokens/new") { UseShellExecute = true });

        _save.Click += async (_, _) => await SaveTokenAsync();
        _start.Click += async (_, _) => await FindAndLaunchAsync();
        Controls.AddRange([title, intro, tokenLabel, _token, _save, help, _start, _status]);

        string? saved = ReadToken();
        if (!string.IsNullOrWhiteSpace(saved))
        {
            _token.Text = saved;
            Shown += async (_, _) => await FindAndLaunchAsync();
        }
    }

    private void SetStatus(string value) => _status.Text = value;

    private Dictionary<string, string> ReadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
                return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_settingsPath))
                    ?? new Dictionary<string, string>();
        }
        catch { }
        return new Dictionary<string, string>();
    }

    private string? ReadToken()
    {
        try
        {
            var settings = ReadSettings();
            if (!settings.TryGetValue("github_token", out var encrypted)) return null;
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(
                Convert.FromBase64String(encrypted), null, DataProtectionScope.CurrentUser));
        }
        catch { return null; }
    }

    private async Task SaveTokenAsync()
    {
        var token = _token.Text.Trim();
        if (token.Length < 20)
        {
            SetStatus("Jeton absent ou trop court. Crée un jeton avec Contents: Read-only.");
            return;
        }
        try
        {
            using var client = CreateClient(token);
            using var response = await client.GetAsync($"https://api.github.com/repos/{Repo}");
            if (!response.IsSuccessStatusCode)
            {
                SetStatus($"GitHub refuse ce jeton ({(int)response.StatusCode}). Vérifie l'accès au dépôt privé.");
                return;
            }
            var settings = ReadSettings();
            settings["github_token"] = Convert.ToBase64String(ProtectedData.Protect(
                Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
            SetStatus("Jeton enregistré de façon chiffrée pour cette session Windows.");
            await FindAndLaunchAsync();
        }
        catch (Exception ex) { SetStatus("Erreur pendant l'enregistrement : " + ex.Message); }
    }

    private static HttpClient CreateClient(string token)
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SURVIVANT-Launcher/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task FindAndLaunchAsync()
    {
        _start.Enabled = false;
        _save.Enabled = false;
        try
        {
            var token = ReadToken() ?? _token.Text.Trim();
            if (string.IsNullOrWhiteSpace(token))
            {
                SetStatus("Colle d'abord ton jeton GitHub, puis clique sur Enregistrer.");
                return;
            }

            SetStatus("Recherche de la dernière version stable sur GitHub…");
            using var client = CreateClient(token);
            using var releasesResponse = await client.GetAsync($"https://api.github.com/repos/{Repo}/releases?per_page=100");
            if (!releasesResponse.IsSuccessStatusCode)
            {
                SetStatus($"Impossible de lire les Releases GitHub ({(int)releasesResponse.StatusCode}). Vérifie le jeton.");
                return;
            }

            using var releasesDoc = JsonDocument.Parse(await releasesResponse.Content.ReadAsStringAsync());
            var remote = releasesDoc.RootElement.EnumerateArray()
                .Where(r => !r.GetProperty("draft").GetBoolean() && !r.GetProperty("prerelease").GetBoolean())
                .SelectMany(r => r.GetProperty("assets").EnumerateArray().Select(a => new
                {
                    Version = ParseVersion(a.GetProperty("name").GetString() ?? ""),
                    Name = a.GetProperty("name").GetString() ?? "",
                    Url = a.GetProperty("url").GetString() ?? "",
                    BrowserUrl = a.GetProperty("browser_download_url").GetString() ?? ""
                }))
                .Where(a => a.Version >= 0 && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(a => a.Version)
                .FirstOrDefault();

            if (remote == null)
            {
                SetStatus("Aucune archive SURVIVANTvgN.zip trouvée dans les Releases stables de GitHub.");
                return;
            }

            Directory.CreateDirectory(_downloads);
            var local = Directory.EnumerateFiles(_downloads, "SURVIVANTvg*.zip", SearchOption.TopDirectoryOnly)
                .Select(p => new { Path = p, Version = ParseVersion(Path.GetFileName(p)) })
                .Where(x => x.Version >= 0)
                .OrderByDescending(x => x.Version)
                .FirstOrDefault();

            string archivePath;
            int chosenVersion;
            if (local != null && local.Version > remote.Version)
            {
                archivePath = local.Path;
                chosenVersion = local.Version;
                SetStatus($"La version locale vg{chosenVersion} est plus récente que GitHub. Préparation…");
            }
            else
            {
                chosenVersion = remote.Version;
                archivePath = Path.Combine(_root, "Telechargements", remote.Name);
                Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
                string installed = Path.Combine(_root, "Versions", "vg" + chosenVersion);
                if (!Directory.Exists(installed))
                {
                    SetStatus($"Téléchargement de vg{chosenVersion} depuis GitHub…");
                    using var request = new HttpRequestMessage(HttpMethod.Get, remote.Url);
                    request.Headers.Accept.Clear();
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
                    using var download = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                    if (!download.IsSuccessStatusCode)
                    {
                        SetStatus($"Échec du téléchargement GitHub ({(int)download.StatusCode}). Aucune version installée n'a été supprimée.");
                        return;
                    }
                    await using var fs = new FileStream(archivePath, FileMode.Create, FileAccess.Write, FileShare.None);
                    await download.Content.CopyToAsync(fs);
                }
            }

            string versionFolder = Path.Combine(_root, "Versions", "vg" + chosenVersion);
            if (!Directory.Exists(versionFolder))
            {
                SetStatus($"Vérification et installation de vg{chosenVersion}…");
                string staging = Path.Combine(_root, "Temporaire", "vg" + chosenVersion + "_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try
                {
                    ExtractSafely(archivePath, staging);
                    var root = ResolveGameRoot(staging);
                    if (!HasLaunchFile(root))
                        throw new InvalidDataException("L'archive ne contient pas de point de démarrage reconnu (SURVIVANT.exe, survivant.py ou main.py).");
                    Directory.CreateDirectory(Path.GetDirectoryName(versionFolder)!);
                    if (Directory.Exists(versionFolder)) Directory.Delete(versionFolder, true);
                    Directory.Move(root, versionFolder);
                }
                catch
                {
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                    throw;
                }
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }

            SetStatus($"Lancement de SURVIVANT vg{chosenVersion}…");
            LaunchGame(versionFolder);
            Close();
        }
        catch (Exception ex)
        {
            SetStatus("Impossible de lancer SURVIVANT : " + ex.Message);
        }
        finally
        {
            _start.Enabled = true;
            _save.Enabled = true;
        }
    }

    private static int ParseVersion(string name)
    {
        var match = Regex.Match(name, @"SURVIVANTvg(\d+)", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out int n) ? n : -1;
    }

    private static void ExtractSafely(string zipPath, string destination)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        string fullDestination = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        foreach (var entry in archive.Entries)
        {
            string target = Path.GetFullPath(Path.Combine(destination, entry.FullName));
            if (!target.StartsWith(fullDestination, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Archive refusée : chemin interne non sécurisé.");
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    private static string ResolveGameRoot(string staging)
    {
        var dirs = Directory.GetDirectories(staging);
        var files = Directory.GetFiles(staging);
        if (files.Length == 0 && dirs.Length == 1) return dirs[0];
        return staging;
    }

    private static bool HasLaunchFile(string root) =>
        new[] { "SURVIVANT.exe", "survivant.exe", "survivant.py", "SURVIVANT.py", "main.py", "interface.py" }
            .Any(name => File.Exists(Path.Combine(root, name)));

    private static void LaunchGame(string root)
    {
        foreach (var name in new[] { "SURVIVANT.exe", "survivant.exe" })
        {
            string exe = Path.Combine(root, name);
            if (File.Exists(exe))
            {
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = root, UseShellExecute = true });
                return;
            }
        }

        string? script = new[] { "survivant.py", "SURVIVANT.py", "main.py", "interface.py" }
            .Select(name => Path.Combine(root, name)).FirstOrDefault(File.Exists);
        if (script == null) throw new FileNotFoundException("Fichier de démarrage introuvable.");

        var psi = new ProcessStartInfo("py")
        {
            WorkingDirectory = root,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("-3");
        psi.ArgumentList.Add(script);
        try { Process.Start(psi); }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Python 3 est nécessaire pour lancer cette archive. Installe Python 3 puis réessaie.", ex);
        }
    }
}