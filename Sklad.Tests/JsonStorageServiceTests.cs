using System.IO;
using sklad.Services;

namespace sklad.Tests;

public class JsonStorageServiceTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    public class Item
    {
        public string Name { get; set; } = string.Empty;
        public int Value { get; set; }
    }

    [Fact]
    public void LoadData_MissingFile_ReturnsEmptyList()
    {
        var storage = new JsonStorageService<Item>("items.json", _dir.FullPath);

        Assert.Empty(storage.LoadData());
        Assert.False(storage.Exists);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsData_IncludingCyrillic()
    {
        var storage = new JsonStorageService<Item>("items.json", _dir.FullPath);
        storage.SaveData(new[]
        {
            new Item { Name = "Бездротова миша", Value = 5 },
            new Item { Name = "Клавіатура", Value = 7 }
        });

        List<Item> loaded = new JsonStorageService<Item>("items.json", _dir.FullPath).LoadData();

        Assert.Equal(2, loaded.Count);
        Assert.Equal("Бездротова миша", loaded[0].Name);
        Assert.Equal(7, loaded[1].Value);
    }

    [Fact]
    public void SaveData_WritesCyrillicAsIs_NotEscaped()
    {
        var storage = new JsonStorageService<Item>("items.json", _dir.FullPath);
        storage.SaveData(new[] { new Item { Name = "Склад", Value = 1 } });

        string text = File.ReadAllText(storage.FilePath);

        Assert.Contains("Склад", text);
        Assert.DoesNotContain("\\u", text);
    }

    [Fact]
    public void LoadData_CorruptFile_ThrowsAndKeepsBackup()
    {
        var storage = new JsonStorageService<Item>("items.json", _dir.FullPath);
        File.WriteAllText(storage.FilePath, "{ це не json ]");

        Assert.Throws<InvalidDataException>(() => storage.LoadData());
        Assert.True(File.Exists(storage.FilePath + ".bak"));
        Assert.Contains("це не json", File.ReadAllText(storage.FilePath));
    }

    [Fact]
    public void SaveData_WhenWriteFails_PreservesExistingFile()
    {
        var storage = new JsonStorageService<Item>("items.json", _dir.FullPath);
        storage.SaveData(new[] { new Item { Name = "До зміни", Value = 2 } });
        Directory.CreateDirectory(storage.FilePath + ".tmp");

        Exception error = Record.Exception(() =>
            storage.SaveData(new[] { new Item { Name = "Після зміни", Value = 3 } }))!;
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Equal("До зміни", storage.LoadData()[0].Name);
    }
}
