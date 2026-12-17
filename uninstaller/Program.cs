using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        const string title = "Désinstallation complète de SURVIVANT";
        var answer = MessageBox.Show(
            "Supprimer complètement SURVIVANT ?\n\nCela effacera le jeu, toutes ses versions, les ressources Arcanum, le runtime Python installé avec le jeu et les raccourcis.\n\nLes archives ZIP situées dans Téléchargements ne seront pas supprimées.",
            title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return;

        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SURVIVANT");
        string publicDocs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments), "SURVIVANT");
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        string script = Path.Combine(Path.GetTempPath(), "SURVIVANT-remove-" + Guid.NewGuid().ToString("N") + ".cmd");

        string q(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";
        string body = "@echo off\r\ntimeout /t 2 /nobreak >nul\r\n" +
            "taskkill /f /im SURVIVANT.exe >nul 2>&1\r\n" +
            "if exist " + q(root) + " rmdir /s /q " + q(root) + "\r\n" +
            "if exist " + q(publicDocs) + " rmdir /s /q " + q(publicDocs) + "\r\n" +
            "if exist " + q(Path.Combine(programs, "SURVIVANT")) + " rmdir /s /q " + q(Path.Combine(programs, "SURVIVANT")) + "\r\n" +
            "if exist " + q(Path.Combine(desktop, "SURVIVANT.lnk")) + " del /f /q " + q(Path.Combine(desktop, "SURVIVANT.lnk")) + "\r\n" +
            "reg delete \"HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\{B2F4D6A8-9C10-4E32-8F54-6A7B8C9D0E11}_is1\" /f >nul 2>&1\r\n" +
            "del /f /q \"%~f0\"\r\n";
        File.WriteAllText(script, body, System.Text.Encoding.Default);
        Process.Start(new ProcessStartInfo("cmd.exe", "/c " + q(script))
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        });
        Application.Exit();
    }
}