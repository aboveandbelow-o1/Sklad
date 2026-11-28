using System.IO;

namespace sklad.Services;

// Відокремлює робочі JSON-файли від папки зібраної програми.
public static class StoragePaths
{
    public static string DataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sklad", "Data");

    // Журнали зберігаються в папці Logs поруч із файлами основного проєкту.
    public static string LogDirectory => Path.Combine(FindProjectDirectory(), "Logs");

    // Під час роботи з Visual Studio шукаємо папку, де знаходиться Sklad.csproj.
    // Після публікації програми використовуємо папку поруч із Sklad.exe.
    private static string FindProjectDirectory()
    {
        DirectoryInfo? folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Sklad.csproj")))
                return folder.FullName;

            folder = folder.Parent;
        }

        return AppContext.BaseDirectory;
    }

    // При першому запуску нової версії переносить наявні файли зі старої папки Data.
    public static void MigrateOldData()
    {
        string oldPath = Path.Combine(AppContext.BaseDirectory, "Data");
        Directory.CreateDirectory(DataDirectory);
        if (!Directory.Exists(oldPath)) return;

        foreach (string name in new[] { "users.json", "products.json", "categories.json" })
        {
            string source = Path.Combine(oldPath, name);
            string target = Path.Combine(DataDirectory, name);
            if (File.Exists(source) && !File.Exists(target))
                File.Copy(source, target);
        }
    }
}
