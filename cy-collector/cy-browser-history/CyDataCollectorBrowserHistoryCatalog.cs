namespace cysirt.kraken.core
{
    /// <summary>
    /// Determines the history format and the layout of the profiles.
    /// </summary>
    internal enum CyDataCollectorBrowserHistoryEngine
    {
        Chromium,
        Firefox
    }

    /// <param name="Variable">Variable of the user the path is relative to: "LOCALAPPDATA" or "APPDATA".</param>
    /// <param name="Path">Folder of the profiles, e.g. "Google\Chrome\User Data".</param>
    internal sealed record CyDataCollectorBrowserHistoryBrowser(string Name, CyDataCollectorBrowserHistoryEngine Engine, string Variable, string Path);

    /// <summary>
    /// Browsers whose history is collected: default installation, all release channels.
    /// </summary>
    internal static class CyDataCollectorBrowserHistoryCatalog
    {
        private const string LocalAppData = "LOCALAPPDATA";
        private const string AppData = "APPDATA";

        public static IReadOnlyList<CyDataCollectorBrowserHistoryBrowser> Browsers { get; } =
        [
            new("Google Chrome", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Google\Chrome\User Data"),
            new("Google Chrome Beta", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Google\Chrome Beta\User Data"),
            new("Google Chrome Dev", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Google\Chrome Dev\User Data"),
            new("Google Chrome Canary", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Google\Chrome SxS\User Data"),
            new("Chromium", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Chromium\User Data"),
            new("Microsoft Edge", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Microsoft\Edge\User Data"),
            new("Microsoft Edge Beta", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Microsoft\Edge Beta\User Data"),
            new("Microsoft Edge Dev", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Microsoft\Edge Dev\User Data"),
            new("Microsoft Edge Canary", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Microsoft\Edge SxS\User Data"),
            new("Brave", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"BraveSoftware\Brave-Browser\User Data"),
            new("Brave Beta", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"BraveSoftware\Brave-Browser-Beta\User Data"),
            new("Brave Nightly", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"BraveSoftware\Brave-Browser-Nightly\User Data"),
            new("Vivaldi", CyDataCollectorBrowserHistoryEngine.Chromium, LocalAppData, @"Vivaldi\User Data"),

            // In the roaming application data, older versions directly in the folder
            new("Opera", CyDataCollectorBrowserHistoryEngine.Chromium, AppData, @"Opera Software\Opera Stable"),
            new("Opera GX", CyDataCollectorBrowserHistoryEngine.Chromium, AppData, @"Opera Software\Opera GX Stable"),

            new("Mozilla Firefox", CyDataCollectorBrowserHistoryEngine.Firefox, AppData, @"Mozilla\Firefox")
        ];
    }
}
