using Lekuk.Platform;

namespace Lekuk.Linux.Tests;

/// <summary>Butuh penyimpan sandi sungguhan yang sudah terbuka, jadi hanya jalan bila LEKUK_RAHASIA diisi. Lihat periksa.yml.</summary>
public sealed class SecretsTests
{
    private sealed class KeyringFact : FactAttribute
    {
        public KeyringFact() { if (Environment.GetEnvironmentVariable("LEKUK_RAHASIA") is null or "") Skip = "Tidak ada penyimpan sandi untuk pengujian."; }
    }

    [KeyringFact]
    public void Key_is_kept_replaced_and_removed_in_the_keyring()
    {
        string scope = "uji-" + Guid.NewGuid().ToString("N");
        var secrets = new Secrets(scope);
        Assert.Null(secrets.Read("kunci"));
        Assert.True(secrets.Write("kunci", "sk-lama"));
        Assert.True(secrets.Write("kunci", "sk-baru é"));
        Assert.True(secrets.Write("lain", "b"));
        // Dibaca lagi dari penyimpannya, bukan dari ingatan.
        Assert.Equal("sk-baru é", Stored(scope, "kunci"));
        Assert.Null(Stored(scope + "x", "kunci")); // folder data lain tidak melihatnya
        Assert.True(secrets.Delete("kunci"));
        Assert.Null(Stored(scope, "kunci"));
        Assert.Equal("b", Stored(scope, "lain"));
        secrets.DeleteAll();
        Assert.Null(Stored(scope, "lain"));
    }

    private static string? Stored(string scope, string name) => Tools.Read("secret-tool", "lookup", "application", "hanzdeck", "scope", scope, "name", name) is { Length: > 0 } text ? text : null;
}
