using SetSnatcher.Infrastructure.Security;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class CookieFileValidatorTests
{
    [Fact]
    public async Task AcceptsNetscapeCookieFileWithoutExposingValues()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path,
                "# Netscape HTTP Cookie File\n.example.test\tTRUE\t/\tTRUE\t2147483647\tsession\tsecret-value\n");

            var result = await CookieFileValidator.ValidateAsync(path);

            Assert.True(result.IsValid);
            Assert.Equal(1, result.CookieCount);
            Assert.DoesNotContain("secret-value", result.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task RejectsJsonExport()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "[{\"name\":\"session\",\"value\":\"secret\"}]");

            var result = await CookieFileValidator.ValidateAsync(path);

            Assert.False(result.IsValid);
            Assert.Equal(0, result.CookieCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ValidatesPastedNetscapeContentInMemory()
    {
        const string content = "# Netscape HTTP Cookie File\n.example.test\tTRUE\t/\tTRUE\t2147483647\tauth\tprivate-value";

        var result = CookieFileValidator.ValidateContent(content);

        Assert.True(result.IsValid);
        Assert.Equal(1, result.CookieCount);
        Assert.DoesNotContain("private-value", result.Message);
    }

    [Fact]
    public async Task PastedStoreWritesOnlyValidatedContent()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"setsnatcher-cookies-{Guid.NewGuid():N}");
        try
        {
            var store = new CookieTextStore(folder);
            var invalid = await store.SaveAsync("not a cookie export");
            Assert.False(invalid.IsValid);
            Assert.False(File.Exists(store.ManagedFilePath));

            var valid = await store.SaveAsync(
                "# Netscape HTTP Cookie File\n.example.test\tTRUE\t/\tTRUE\t2147483647\tauth\tprivate-value");
            Assert.True(valid.IsValid);
            Assert.True(File.Exists(store.ManagedFilePath));
            Assert.True(store.Owns(store.ManagedFilePath));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                foreach (var file in Directory.EnumerateFiles(folder))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
