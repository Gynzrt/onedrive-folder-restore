using Microsoft.Win32;

namespace OneDriveFolderRestore.Core.Environment;

/// <summary>Reads OneDrive accounts and policies from the registry (read-only access).</summary>
public sealed class RegistryOneDriveConfigurationReader : IOneDriveConfigurationReader
{
    private const string AccountsKey = @"Software\Microsoft\OneDrive\Accounts";

    private static readonly string[] PolicyKeys =
    [
        @"SOFTWARE\Policies\Microsoft\OneDrive",
        @"SOFTWARE\Policies\Microsoft\Windows\OneDrive",
    ];

    public OneDriveConfiguration Read() => new(ReadAccounts(), ReadPolicies());

    private static List<OneDriveAccount> ReadAccounts()
    {
        var accounts = new List<OneDriveAccount>();
        using var root = Registry.CurrentUser.OpenSubKey(AccountsKey, writable: false);
        if (root is null)
        {
            return accounts;
        }

        foreach (var name in root.GetSubKeyNames())
        {
            using var key = root.OpenSubKey(name, writable: false);
            if (key?.GetValue("UserFolder") is not string folder || string.IsNullOrWhiteSpace(folder))
            {
                continue;
            }

            var isBusiness = name.StartsWith("Business", StringComparison.OrdinalIgnoreCase)
                || (key.GetValue("Business") is int b && b == 1);
            accounts.Add(new OneDriveAccount(name, isBusiness, folder, key.GetValue("DisplayName") as string));
        }

        return accounts;
    }

    private static List<OneDrivePolicy> ReadPolicies()
    {
        var policies = new List<OneDrivePolicy>();
        foreach (var (hiveName, hive) in new[] { ("HKLM", Registry.LocalMachine), ("HKCU", Registry.CurrentUser) })
        {
            foreach (var keyPath in PolicyKeys)
            {
                using var key = hive.OpenSubKey(keyPath, writable: false);
                if (key is null)
                {
                    continue;
                }

                foreach (var valueName in key.GetValueNames())
                {
                    var value = key.GetValue(valueName);
                    policies.Add(new OneDrivePolicy(hiveName, keyPath, valueName, FormatValue(value)));
                }
            }
        }

        return policies;
    }

    private static string FormatValue(object? value) => value switch
    {
        null => string.Empty,
        string[] items => string.Join(";", items),
        byte[] bytes => Convert.ToHexString(bytes),
        _ => value.ToString() ?? string.Empty,
    };
}
