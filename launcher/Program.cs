using System.Text.Json;

namespace SURVIVANT.Launcher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        string installRoot = AppContext.BaseDirectory;
        string localRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SURVIVANT");

        string[] userFolders =
        [
            "Configuration", "Sauvegardes", "Journaux",
            "Cache", "Telechargements", "Temporaire"
        ];
        foreach (string folder in userFolders)
            Directory.CreateDirectory(Path.Combine(localRoot, folder));

        foreach (string folder in new[]
        {
            "Launcher", "Versions", Path.Combine("Assets", "Arcanum"),
            "Runtime", "Manifests"
        })
            Directory.CreateDirectory(Path.Combine(installRoot, folder));

        string settingsPath = Path.Combine(localRoot, "Configuration", "settings.json");
        if (!File.Exists(settingsPath))
        {
            var settings = new
            {
                schema_version = 1,
                selected_version = (string?)null,
                auto_update = true,
                install_root = installRoot
            };
            File.WriteAllText(settingsPath,
                JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }

        string message =
            "L'architecture de SURVIVANT est prête.\n\n" +
            "Le lanceur et les dossiers personnels ont été initialisés. " +
            "Aucune version du jeu n'est encore publiée dans ce dépôt.\n\n" +
            "Le téléchargement et la sélection automatique des versions seront ajoutés " +
            "dans une prochaine étape.\n\n" +
            "Dossier du programme :\n" + installRoot + "\n\n" +
            "Données de cette session Windows :\n" + localRoot;

        using var form = new Form
        {
            Text = "SURVIVANT — Lanceur",
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(560, 300),
            BackColor = Color.FromArgb(25, 25, 29),
            ForeColor = Color.Gainsboro,
            Font = new Font("Segoe UI", 9F)
        };
        var title = new Label
        {
            Text = "SURVIVANT",
            Font = new Font("Segoe UI Semibold", 22F, FontStyle.Bold),
            ForeColor = Color.FromArgb(224, 190, 112),
            AutoSize = true,
            Location = new Point(24, 20)
        };
        var body = new Label
        {
            Text = message,
            Location = new Point(26, 72),
            Size = new Size(510, 175),
            ForeColor = Color.Gainsboro
        };
        var close = new Button
        {
            Text = "Fermer",
            DialogResult = DialogResult.OK,
            Location = new Point(430, 255),
            Size = new Size(105, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(65, 58, 45),
            ForeColor = Color.White
        };
        form.Controls.AddRange([title, body, close]);
        form.AcceptButton = close;
        form.ShowDialog();
    }
}
