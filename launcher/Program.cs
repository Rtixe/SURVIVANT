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

            // La version du jeu est toujours la plus haute version vgN publiée en Release stable.
            // Aucun numéro minimal n'est imposé : le launcher suit les prochaines versions automatiquement.
            var latestGame = releases
                .SelectMany(release => release.GetProperty("assets").EnumerateArray()
                    .Select(asset => new
                    {
                        Version = ParseVersion(asset.GetProperty("name").GetString() ?? ""),
                        Name = asset.GetProperty("name").GetString() ?? "",
                        Url = asset.GetProperty("browser_download_url").GetString() ?? "",
                        Digest = asset.TryGetProperty("digest", out var gd) ? gd.GetString() : null,
                        PublishedAt = release.GetProperty("published_at").GetDateTimeOffset()
                    }))
                .Where(x => x.Version >= 0 && !string.IsNullOrWhiteSpace(x.Url))
                .OrderByDescending(x => x.Version)
                .ThenByDescending(x => x.PublishedAt)
                .FirstOrDefault();

            if (latestGame is null)
                throw new InvalidDataException(
                    "Aucune version stable SURVIVANTvgN.zip n'a été trouvée dans les Releases GitHub.");

            // Le pack de ressources peut être publié séparément de l'archive du jeu.
            var latestAssets = releases
                .SelectMany(release => release.GetProperty("assets").EnumerateArray()
                    .Where(asset => string.Equals(
                        asset.GetProperty("name").GetString(),
                        "Asset.zip",
                        StringComparison.OrdinalIgnoreCase))
                    .Select(asset => new
                    {
                        Url = asset.GetProperty("browser_download_url").GetString() ?? "",
                        Digest = asset.TryGetProperty("digest", out var pd) ? pd.GetString() : null,
                        PublishedAt = release.GetProperty("published_at").GetDateTimeOffset()
                    }))
                .Where(x => !string.IsNullOrWhiteSpace(x.Url))
                .OrderByDescending(x => x.PublishedAt)
                .FirstOrDefault();

            var latestInventory = releases
                .SelectMany(release => release.GetProperty("assets").EnumerateArray()
                    .Where(asset => string.Equals(
                        asset.GetProperty("name").GetString(),
                        "inventaire_arcanum.zip",
                        StringComparison.OrdinalIgnoreCase))
                    .Select(asset => new
                    {
                        Url = asset.GetProperty("browser_download_url").GetString() ?? "",
                        Digest = asset.TryGetProperty("digest", out var id) ? id.GetString() : null,
                        PublishedAt = release.GetProperty("published_at").GetDateTimeOffset()
                    }))
                .Where(x => !string.IsNullOrWhiteSpace(x.Url))
                .OrderByDescending(x => x.PublishedAt)
                .FirstOrDefault();

            // Pack de bâtiments Arcanum, publié séparément dans la Release vg86.
            var latestBuildings = releases
                .SelectMany(release => release.GetProperty("assets").EnumerateArray()
                    .Where(asset => string.Equals(
                        asset.GetProperty("name").GetString(),
                        "01_Batiments_Facades_sprites_individuels.zip",
                        StringComparison.OrdinalIgnoreCase))
                    .Select(asset => new
                    {
                        Url = asset.GetProperty("browser_download_url").GetString() ?? "",
                        Digest = asset.TryGetProperty("digest", out var bd) ? bd.GetString() : null,
                        PublishedAt = release.GetProperty("published_at").GetDateTimeOffset()
                    }))
                .Where(x => !string.IsNullOrWhiteSpace(x.Url))
                .OrderByDescending(x => x.PublishedAt)
                .FirstOrDefault();

            if (latestAssets is null && !HasGameAssetPacks())
                throw new InvalidDataException("Asset.zip est introuvable dans les Releases GitHub.");
            if (latestInventory is null && !HasInventoryAssets())
                throw new InvalidDataException("inventaire_arcanum.zip est introuvable dans les Releases GitHub.");
            if (latestBuildings is null && !HasBuildingAssets())
                throw new InvalidDataException("01_Batiments_Facades_sprites_individuels.zip est introuvable dans les Releases GitHub.");

            var package = new ReleasePackage(
                latestGame.Version,
                latestGame.Name,
                latestGame.Url,
                latestGame.Digest,
                latestAssets?.Url ?? "",
                latestAssets?.Digest,
                latestInventory?.Url ?? "",
                latestInventory?.Digest,
                latestBuildings?.Url ?? "",
                latestBuildings?.Digest);

            string versionFolder = Path.Combine(_root, "Versions", "vg" + package.Version);
            string downloadFolder = Path.Combine(_root, "_telechargements");
            Directory.CreateDirectory(downloadFolder);

            if (!IsValidGame(versionFolder))
            {
                string gameArchive = Path.Combine(downloadFolder, package.GameName);
                SetStatus($"Téléchargement de SURVIVANT vg{package.Version}…");
                await DownloadVerifiedAsync(client, package.GameUrl, gameArchive, package.GameDigest);

                string staging = Path.Combine(_root, "_temp", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try
                {
                    ExtractSafely(gameArchive, staging);
                    string gameRoot = ResolveGameRoot(staging);
                    if (!HasLaunchFiles(gameRoot))
                        throw new InvalidDataException("L’archive vg" + package.Version +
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

            if (!HasGameAssetPacks())
            {
                string assetsArchive = Path.Combine(downloadFolder, "Asset.zip");
                SetStatus("Téléchargement des ressources Arcanum…");
                await DownloadVerifiedAsync(client, package.AssetsUrl, assetsArchive, package.AssetsDigest);
                string staging = Path.Combine(_root, "_temp", "assets_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try
                {
                    ExtractSafely(assetsArchive, staging);
                    // Asset.zip peut contenir directement les ressources ou des archives
                    // séparées (Compétences.zip, Monstres.zip, objets.zip).
                    // Dans ce dernier cas, il faut aussi extraire ces archives imbriquées.
                    string destination = Path.Combine(_root, "SURVIVANT_Assets", "arcanum");
                    string[] nestedArchives = Directory.GetFiles(staging, "*.zip", SearchOption.AllDirectories);
                    if (nestedArchives.Length > 0)
                    {
                        foreach (string nestedArchive in nestedArchives)
                            ExtractSafely(nestedArchive, destination);
                    }
                    else
                    {
                        string payload = ResolveAssetPayload(staging);
                        CopyDirectory(payload, destination);
                    }
                }
                finally
                {
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                }
                if (!HasGameAssetPacks())
                    throw new InvalidDataException("Asset.zip ne contient pas les dossiers Compétences, Monstres et objets après extraction.");
            }

            // Les ressources de base (HUD, inventaire, terrains, arbres et maison)
            // sont un pack distinct. Elles doivent être extraites directement à la racine
            // de SURVIVANT_Assets\\arcanum, car interface.py les charge depuis ce dossier.
            if (!HasInventoryAssets())
            {
                string inventoryArchive = Path.Combine(downloadFolder, "inventaire_arcanum.zip");
                SetStatus("Téléchargement des assets de l’interface et du monde…");
                await DownloadVerifiedAsync(client, package.InventoryUrl, inventoryArchive, package.InventoryDigest);
                string destination = Path.Combine(_root, "SURVIVANT_Assets", "arcanum");
                string staging = Path.Combine(_root, "_temp", "inventory_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try
                {
                    ExtractSafely(inventoryArchive, staging);
                    CopyDirectory(staging, destination);
                }
                finally
                {
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                }
                if (!HasInventoryAssets())
                    throw new InvalidDataException("Les assets de base n’ont pas tous été installés dans SURVIVANT_Assets\\arcanum.");
            }

            // Les bâtiments sont installés dans le dossier partagé attendu par interface.py.
            if (!HasBuildingAssets())
            {
                string buildingsArchive = Path.Combine(downloadFolder, "01_Batiments_Facades_sprites_individuels.zip");
                SetStatus("Téléchargement des bâtiments Arcanum…");
                await DownloadVerifiedAsync(client, package.BuildingsUrl, buildingsArchive, package.BuildingsDigest);
                string staging = Path.Combine(_root, "_temp", "buildings_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try
                {
                    ExtractSafely(buildingsArchive, staging);
                    string source = FindNamedDirectory(staging, "01_Batiments_Facades_sprites_individuels")
                        ?? throw new InvalidDataException("Le ZIP des bâtiments ne contient pas le dossier attendu.");
                    string destination = Path.Combine(_root, "SURVIVANT_Assets", "arcanum", "01_Batiments_Facades_sprites_individuels");
                    CopyDirectory(source, destination);
                }
                finally
                {
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                }
                if (!HasBuildingAssets())
                    throw new InvalidDataException("Le pack des bâtiments a été extrait, mais les neuf sprites requis restent introuvables.");
            }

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
            string launchLog = Path.Combine(logsFolder, $"demarrage-vg{package.Version}.log");
            File.WriteAllText(launchLog,
                $"Démarrage SURVIVANT vg{package.Version}{Environment.NewLine}" +
                $"Python : {python}{Environment.NewLine}" +
                $"Script : {Path.Combine(versionFolder, "Code", "interface.py")}{Environment.NewLine}" +
                $"Dossier : {versionFolder}{Environment.NewLine}{Environment.NewLine}");

            SetStatus($"Démarrage de SURVIVANT vg{package.Version}…");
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
            SetStatus($"Processus SURVIVANT vg{package.Version} démarré. Journal : {launchLog}");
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

    private bool HasGameAssetPacks()
    {
        string root = Path.Combine(_root, "SURVIVANT_Assets", "arcanum");
        return Directory.Exists(Path.Combine(root, "Compétences")) &&
               Directory.Exists(Path.Combine(root, "Monstres")) &&
               Directory.Exists(Path.Combine(root, "objets"));
    }

    private bool HasBuildingAssets()
    {
        string root = Path.Combine(_root, "SURVIVANT_Assets", "arcanum", "01_Batiments_Facades_sprites_individuels");
        string[] requiredFiles =
        [
            Path.Combine("bakery_AA_tileset_2", "bakery_AA_tileset_2_001.png"),
            Path.Combine("barracks_light_AA_tileset_2", "barracks_light_AA_tileset_2_001.png"),
            Path.Combine("chapel_AA_tileset_1_2", "chapel_AA_tileset_1_2_001.png"),
            Path.Combine("foresters_lodge_AA_tileset_1_2", "foresters_lodge_AA_tileset_1_2_001.png"),
            Path.Combine("half_timbered_house_AA_tileset_1_2", "half_timbered_house_AA_tileset_1_2_001.png"),
            Path.Combine("market_place_AA_tileset_2", "market_place_AA_tileset_2_001.png"),
            Path.Combine("pub_AA_tileset_2", "pub_AA_tileset_2_002.png"),
            Path.Combine("smithy_AA_tileset_2", "smithy_AA_tileset_2_001.png"),
            Path.Combine("windmill_tileset_AA_2", "windmill_tileset_AA_2_002.png")
        ];
        return requiredFiles.All(name => File.Exists(Path.Combine(root, name)));
    }

    private static string? FindNamedDirectory(string root, string name)
    {
        if (string.Equals(Path.GetFileName(root), name, StringComparison.OrdinalIgnoreCase))
            return root;
        return Directory.GetDirectories(root, "*", SearchOption.AllDirectories)
            .FirstOrDefault(dir => string.Equals(Path.GetFileName(dir), name, StringComparison.OrdinalIgnoreCase));
    }

    private bool HasInventoryAssets()
    {
        string root = Path.Combine(_root, "SURVIVANT_Assets", "arcanum");
        string[] requiredFiles =
        [
            "inventaire_arcanum.png", "barre_inventaire_arcanum.png", "hud_barre.png",
            "vg5_segment_pv.png", "vg5_segment_mana.png", "arbre_iso.png", "maison.png",
            "terrain_herbe.png", "terrain_terre.png", "terrain_chemin.png",
            "mapping_icones.json"
        ];
        return requiredFiles.All(name => File.Exists(Path.Combine(root, name)));
    }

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

        throw new InvalidDataException("Asset.zip ne contient pas de dossier arcanum ni de fichiers de ressources identifiables.");
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var directory in Directory.GetDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    private sealed record ReleasePackage(
        int Version, string GameName, string GameUrl, string? GameDigest,
        string AssetsUrl, string? AssetsDigest,
        string InventoryUrl, string? InventoryDigest,
        string BuildingsUrl, string? BuildingsDigest);
}
