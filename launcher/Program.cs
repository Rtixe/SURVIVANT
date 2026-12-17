using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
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
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SURVIVANT");
    private readonly Label _status = new() { AutoSize = false, Width = 520, Height = 90 };
    private readonly Button _start = new() { Text = "Installer / lancer SURVIVANT", Width = 260, Height = 36 };
    private readonly HttpClient _http = new();

    public LauncherForm()
    {
        Directory.CreateDirectory(_root);
        Text = "SURVIVANT — Installation et lancement";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        ClientSize = new Size(570, 255);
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
            Text = "Le programme récupère automatiquement le jeu et ses ressources depuis GitHub.",
            Location = new Point(27, 70),
            Size = new Size(515, 42)
        };
        _start.Location = new Point(27, 135);
        _status.Location = new Point(27, 190);
        _status.ForeColor = Color.FromArgb(220, 205, 170);
        _status.Text = "Prêt.";
        _start.Click += async (_, _) => await FindAndLaunchAsync();
        Controls.AddRange([title, intro, _start, _status]);
    }

    private void SetStatus(string value)
    {
        _status.Text = value;
        _status.Refresh();
    }

    private async Task FindAndLaunchAsync()
    {
        _start.Enabled = false;
        try
        {
            SetStatus("Connexion à GitHub…");
            using var client = CreateClient();
            using var response = await client.GetAsync(
                $"https://api.github.com/repos/{Repo}/releases?per_page=100");
            response.EnsureSuccessStatusCode();

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var releases = document.RootElement.EnumerateArray()
                .Where(r => !r.GetProperty("draft").GetBoolean() &&
                            !r.GetProperty("prerelease").GetBoolean())
                .ToArray();

            // Les ressources sont publiées dans la release vg86. On lit sa liste réelle
            // à chaque lancement : aucun nom d'archive d'assets n'est codé en dur.
            var resourceRelease = releases.FirstOrDefault(r =>
                string.Equals(r.GetProperty("tag_name").GetString(), "vg86", StringComparison.OrdinalIgnoreCase));
            if (resourceRelease.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("La release de ressources vg86 est introuvable.");

            var releaseAssets = resourceRelease.GetProperty("assets").EnumerateArray().ToArray();
            var latestGame = releases
                .SelectMany(release => release.GetProperty("assets").EnumerateArray())
                .Select(asset => new
                {
                    Version = ParseVersion(asset.GetProperty("name").GetString() ?? ""),
                    Name = asset.GetProperty("name").GetString() ?? "",
                    Url = asset.GetProperty("browser_download_url").GetString() ?? "",
                    Digest = asset.TryGetProperty("digest", out var gd) ? gd.GetString() : null
                })
                .Where(x => x.Version >= 0 &&
                            x.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrWhiteSpace(x.Url))
                .OrderByDescending(x => x.Version)
                .FirstOrDefault();

            if (latestGame is null)
                throw new InvalidDataException("Aucune archive SURVIVANTvgN.zip n'est présente dans la release vg86.");

            // Tous les autres fichiers de la release sont des ressources : on exclut
            // toutes les anciennes archives du jeu, puis on traite chaque asset découvert.
            var resourceAssets = releaseAssets
                .Select(asset => new
                {
                    Name = asset.GetProperty("name").GetString() ?? "",
                    Url = asset.GetProperty("browser_download_url").GetString() ?? "",
                    Digest = asset.TryGetProperty("digest", out var rd) ? rd.GetString() : null,
                    Size = asset.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0L
                })
                .Where(x => ParseVersion(x.Name) < 0 &&
                            !string.IsNullOrWhiteSpace(x.Url) &&
                            !string.IsNullOrWhiteSpace(x.Name))
                .ToArray();

            string versionFolder = Path.Combine(_root, "Versions", "vg" + latestGame.Version);
            string downloadFolder = Path.Combine(_root, "_telechargements");
            string assetRoot = Path.Combine(_root, "SURVIVANT_Assets", "arcanum");
            Directory.CreateDirectory(downloadFolder);
            Directory.CreateDirectory(assetRoot);

            if (!IsValidGame(versionFolder))
            {
                string gameArchive = Path.Combine(downloadFolder, latestGame.Name);
                SetStatus($"Téléchargement de SURVIVANT vg{latestGame.Version}…");
                await DownloadVerifiedAsync(client, latestGame.Url, gameArchive, latestGame.Digest);

                string staging = Path.Combine(_root, "_temp", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try
                {
                    ExtractSafely(gameArchive, staging);
                    string gameRoot = ResolveGameRoot(staging);
                    if (!HasLaunchFiles(gameRoot))
                        throw new InvalidDataException("L’archive vg" + latestGame.Version +
                            " ne contient pas Code/interface.py, survivant.py et Data.");
                    if (Directory.Exists(versionFolder)) Directory.Delete(versionFolder, true);
                    Directory.CreateDirectory(Path.GetDirectoryName(versionFolder)!);
                    Directory.Move(gameRoot, versionFolder);
                }
                finally
                {
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                }
            }

            // Le manifeste évite de retélécharger les packs inchangés à chaque lancement.
            // Un nouvel asset ajouté à vg86 ou un fichier modifié est détecté automatiquement.
            string manifestPath = Path.Combine(_root, "AssetsManifest.json");
            var installedAssets = File.Exists(manifestPath)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(manifestPath))
                    ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var asset in resourceAssets)
            {
                string fingerprint = asset.Digest ?? (asset.Name + ":" + asset.Size);
                if (installedAssets.TryGetValue(asset.Name, out string? installedFingerprint) &&
                    string.Equals(installedFingerprint, fingerprint, StringComparison.Ordinal) &&
                    Directory.Exists(assetRoot))
                    continue;

                string assetPath = Path.Combine(downloadFolder, asset.Name);
                SetStatus($"Téléchargement de la ressource {asset.Name}…");
                await DownloadVerifiedAsync(client, asset.Url, assetPath, asset.Digest);

                // Les ZIP sont extraits dans le dossier partagé Arcanum. Les ZIP
                // imbriqués (présents dans Asset.zip) sont eux aussi extraits.
                // Les autres fichiers de la release sont téléchargés et conservés dans
                // _telechargements, sans leur inventer une destination.
                if (asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    string staging = Path.Combine(_root, "_temp", "asset_" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(staging);
                    try
                    {
                        ExtractSafely(assetPath, staging);
                        string[] nestedArchives = Directory.GetFiles(staging, "*.zip", SearchOption.AllDirectories);
                        if (nestedArchives.Length > 0)
                        {
                            foreach (string nestedArchive in nestedArchives)
                                ExtractSafely(nestedArchive, assetRoot);
                            CopyDirectory(staging, assetRoot);
                        }
                        else
                        {
                            string payload = ResolveAssetPayload(staging);
                            CopyDirectory(payload, assetRoot);
                        }
                    }
                    finally
                    {
                        if (Directory.Exists(staging)) Directory.Delete(staging, true);
                    }
                }

                installedAssets[asset.Name] = fingerprint;
                File.WriteAllText(manifestPath, JsonSerializer.Serialize(installedAssets,
                    new JsonSerializerOptions { WriteIndented = true }));
            }

            if (!Directory.EnumerateFileSystemEntries(assetRoot, "*", SearchOption.AllDirectories).Any())
                throw new InvalidDataException("Aucune ressource n’a été installée depuis la release vg86.");

            string runtimeFolder = Path.Combine(_root, "Runtime", "Python");
            string pythonw = Path.Combine(runtimeFolder, "pythonw.exe");
            string python = Path.Combine(runtimeFolder, "python.exe");
            if (!File.Exists(pythonw) || !File.Exists(python))
            {
                // Le runtime complet est préparé pendant la compilation CI, puis distribué
                // comme ZIP. Le PC utilisateur n'exécute donc aucun installateur Python.
                var runtimeAsset = FindRuntimeAsset(releases);
                if (runtimeAsset is null)
                    throw new FileNotFoundException(
                        "Le paquet SURVIVANT-Python-3.13.11-win64.zip est absent des Releases GitHub.");
                SetStatus("Téléchargement du runtime Python…");
                string runtimeArchive = Path.Combine(downloadFolder, "SURVIVANT-Python-3.13.11-win64.zip");
                await DownloadVerifiedAsync(client, runtimeAsset.Value.Url, runtimeArchive, runtimeAsset.Value.Digest);
                if (Directory.Exists(runtimeFolder)) Directory.Delete(runtimeFolder, true);
                Directory.CreateDirectory(runtimeFolder);
                SetStatus("Extraction du runtime Python…");
                ExtractSafely(runtimeArchive, runtimeFolder);

                if (!File.Exists(pythonw) || !File.Exists(python))
                    throw new InvalidDataException(
                        "Le paquet Python téléchargé est incomplet : python.exe ou pythonw.exe est absent de " +
                        runtimeFolder + ".");
            }

            // Utiliser python.exe (et non pythonw.exe) avec journalisation :
            // pythonw masque les exceptions et faisait croire que le jeu avait démarré.
            string logsFolder = Path.Combine(_root, "Logs");
            Directory.CreateDirectory(logsFolder);
            string launchLog = Path.Combine(logsFolder, $"demarrage-vg{latestGame.Version}.log");
            File.WriteAllText(launchLog,
                $"Démarrage SURVIVANT vg{latestGame.Version}{Environment.NewLine}" +
                $"Python : {python}{Environment.NewLine}" +
                $"Script : {Path.Combine(versionFolder, "Code", "interface.py")}{Environment.NewLine}" +
                $"Dossier : {versionFolder}{Environment.NewLine}{Environment.NewLine}");

            SetStatus($"Démarrage de SURVIVANT vg{latestGame.Version}…");
            var psi = new ProcessStartInfo(python)
            {
                WorkingDirectory = versionFolder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.Environment["PYTHONUNBUFFERED"] = "1";
            psi.Environment["PYTHONFAULTHANDLER"] = "1";
            psi.ArgumentList.Add(Path.Combine(versionFolder, "Code", "interface.py"));

            var gameProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
            gameProcess.OutputDataReceived += (_, e) =>
            {
                if (e.Data is not null)
                    File.AppendAllText(launchLog, e.Data + Environment.NewLine);
            };
            gameProcess.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is not null)
                    File.AppendAllText(launchLog, "[ERREUR] " + e.Data + Environment.NewLine);
            };
            gameProcess.Exited += (_, _) =>
            {
                File.AppendAllText(launchLog,
                    $"{Environment.NewLine}Processus Python terminé. Code : {gameProcess.ExitCode}{Environment.NewLine}");
            };
            if (!gameProcess.Start())
                throw new InvalidOperationException("Windows n’a pas réussi à démarrer Python.");
            gameProcess.BeginOutputReadLine();
            gameProcess.BeginErrorReadLine();
            SetStatus($"Processus SURVIVANT vg{latestGame.Version} démarré. Journal : {launchLog}");
        }
        catch (Exception ex)
        {
            SetStatus("Erreur : " + ex.Message);
        }
        finally
        {
            _start.Enabled = true;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SURVIVANT-Setup/2.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private static int ParseVersion(string name)
    {
        var match = Regex.Match(name, @"SURVIVANTvg(\d+)", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out int n) ? n : -1;
    }

    private static bool IsValidGame(string folder) =>
        Directory.Exists(folder) && HasLaunchFiles(folder);

    private static bool HasLaunchFiles(string root) =>
        File.Exists(Path.Combine(root, "Code", "interface.py")) &&
        File.Exists(Path.Combine(root, "Code", "combat_system.py")) &&
        File.Exists(Path.Combine(root, "Code", "quest_adapter.py")) &&
        File.Exists(Path.Combine(root, "survivant.py")) &&
        Directory.Exists(Path.Combine(root, "Data"));

    private static (string Url, string? Digest)? FindRuntimeAsset(JsonElement[] releases)
    {
        foreach (var release in releases)
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "";
            if (string.Equals(name, "SURVIVANT-Python-3.13.11-win64.zip", StringComparison.OrdinalIgnoreCase))
                return (asset.GetProperty("browser_download_url").GetString() ?? "",
                    asset.TryGetProperty("digest", out var digest) ? digest.GetString() : null);
        }
        return null;
    }

    private static async Task DownloadVerifiedAsync(
        HttpClient client, string url, string destination, string? expectedDigest)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new InvalidDataException("URL GitHub de téléchargement absente.");
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        string temporary = destination + ".part";
        await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            await response.Content.CopyToAsync(output);

        if (!string.IsNullOrWhiteSpace(expectedDigest) && expectedDigest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            await using var input = File.OpenRead(temporary);
            string actual = Convert.ToHexString(await SHA256.HashDataAsync(input)).ToLowerInvariant();
            if (!string.Equals(actual, expectedDigest["sha256:".Length..], StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(temporary);
                throw new InvalidDataException("La vérification SHA-256 du fichier téléchargé a échoué.");
            }
        }
        if (File.Exists(destination)) File.Delete(destination);
        File.Move(temporary, destination);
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
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal) ||
                entry.FullName.EndsWith("\\", StringComparison.Ordinal))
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
        return Directory.GetFiles(staging).Length == 0 && dirs.Length == 1 ? dirs[0] : staging;
    }

    private static string ResolveAssetsRoot(string staging)
    {
        string direct = Path.Combine(staging, "SURVIVANT_Assets");
        if (Directory.Exists(direct)) return direct;
        foreach (var dir in Directory.GetDirectories(staging, "*", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFileName(dir), "SURVIVANT_Assets", StringComparison.OrdinalIgnoreCase))
                return dir;
        }
        throw new InvalidDataException("Le pack ne contient pas le dossier SURVIVANT_Assets.");
    }

    private static string ResolveAssetPayload(string staging)
    {
        string shared = Path.Combine(staging, "SURVIVANT_Assets", "arcanum");
        if (Directory.Exists(shared)) return shared;

        foreach (var dir in Directory.GetDirectories(staging, "*", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFileName(dir), "arcanum", StringComparison.OrdinalIgnoreCase))
                return dir;
        }

        if (Directory.GetFiles(staging).Length > 0) return staging;
        var top = Directory.GetDirectories(staging);
        if (top.Length == 1) return top[0];

        // Plusieurs dossiers de ressources à la racine sont également valides :
        // on conserve leur arborescence plutôt que de refuser un pack inconnu.
        return staging;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
        {
            if (Path.GetExtension(file).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                continue;
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        }
        foreach (var directory in Directory.GetDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

}
