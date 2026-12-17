using System.Text.Json;

namespace MailCleaner;

// Hasła i klucz API w SecureStorage (szyfrowane), decyzje o nadawcach w Preferences.
public static class Store
{
    public const string Keep = "keep";
    public const string Delete = "delete";

    public static async Task<Dictionary<string, string>> AccountsAsync()
    {
        var json = await SecureStorage.Default.GetAsync("accounts");
        return json is null ? new() : JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
    }

    public static Task SaveAccountsAsync(Dictionary<string, string> accounts) =>
        SecureStorage.Default.SetAsync("accounts", JsonSerializer.Serialize(accounts));

    public static Task<string?> ApiKeyAsync() => SecureStorage.Default.GetAsync("apikey");
    public static Task SaveApiKeyAsync(string key) => SecureStorage.Default.SetAsync("apikey", key);

    public static Dictionary<string, string> Rules() =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(Preferences.Default.Get("rules", "{}"))!;

    public static void SetRule(string sender, string rule)
    {
        var rules = Rules();
        rules[sender] = rule;
        Preferences.Default.Set("rules", JsonSerializer.Serialize(rules));
    }

    public static void ClearRules() => Preferences.Default.Remove("rules");
}
